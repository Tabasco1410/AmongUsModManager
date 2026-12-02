using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using AmongUsModManager.Models;
using Windows.Security.Credentials;

namespace AmongUsModManager.Models.Services
{
    public static class SupportService
    {
        private const string ProjectId = "amongusmodmanager";
        private const string ApiKey = "AIzaSyAikPxDPRA2H7Npld7D7QYZP7OvEJePBgw";
        private const string VaultResource = "AmongUsModManager-SupportFirebaseAuth";
        private const string VaultUsername = "anonymous-user";
        private const int MessageLimit = 5000;
        private const string DocumentsResourceName =
            $"projects/{ProjectId}/databases/(default)/documents";
        private static readonly string DocumentsUrl =
            $"https://firestore.googleapis.com/v1/projects/{ProjectId}/databases/(default)/documents";
        private static readonly HttpClient Http = new();
        private static readonly SemaphoreSlim AuthLock = new(1, 1);
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };
        private static FirebaseSession? _cachedSession;

        public static async Task<CreatedSupportTicket> CreateTicketAsync(
            string category, string subject, string message)
        {
            category = category.Trim().ToLowerInvariant();
            subject = subject.Trim();
            message = message.Trim();
            ValidateNewTicket(category, subject, message);

            var session = await GetSessionAsync();
            string ticketId = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
            const string messageId = "initial";
            string ticketPath = $"{DocumentsUrl}/supportTickets/{ticketId}";
            string messagePath = $"{ticketPath}/messages/{messageId}";
            string supportLimitPath = $"{DocumentsUrl}/supportLimits/{session.UserId}";

            var ticketFields = new JsonObject
            {
                ["ownerUid"] = StringValue(session.UserId),
                ["category"] = StringValue(category),
                ["subject"] = StringValue(subject),
                ["status"] = StringValue("open"),
                ["lastSender"] = StringValue("user"),
                ["appVersion"] = StringValue(
                    typeof(SupportService).Assembly.GetName().Version?.ToString() ?? ""),
                ["source"] = StringValue("app")
            };
            var messageFields = new JsonObject
            {
                ["ownerUid"] = StringValue(session.UserId),
                ["sender"] = StringValue("user"),
                ["body"] = StringValue(message),
                ["discordNotified"] = new JsonObject { ["booleanValue"] = false }
            };

            await CommitAsync(session.IdToken, new JsonArray
            {
                BuildWrite(supportLimitPath, new JsonObject(),
                    new[] { "lastTicketAt" }, new[] { "lastTicketAt" }),
                BuildWrite(ticketPath, ticketFields, null,
                    new[] { "createdAt", "updatedAt", "lastUserMessageAt" }, mustNotExist: true),
                BuildWrite(messagePath, messageFields, null,
                    new[] { "createdAt" }, mustNotExist: true)
            });

            return new CreatedSupportTicket { TicketId = ticketId };
        }

        public static async Task<SupportTicketThread> GetThreadAsync(
            string ticketId, DateTime? lastKnownUpdatedAt = null, bool forceRefresh = false)
        {
            ValidateTicketId(ticketId);
            var session = await GetSessionAsync();
            string ticketPath = $"{DocumentsUrl}/supportTickets/{ticketId}";
            using var ticketDocument = await GetDocumentAsync(session.IdToken, ticketPath);
            var ticket = ParseTicket(ticketId, ticketDocument.RootElement);

            if (!forceRefresh && lastKnownUpdatedAt.HasValue
                && ticket.UpdatedAt <= lastKnownUpdatedAt.Value)
            {
                return new SupportTicketThread
                {
                    Ticket = ticket,
                    MessagesChanged = false
                };
            }

            var messages = await GetMessagesAsync(session.IdToken, session.UserId, ticketPath);
            return new SupportTicketThread
            {
                Ticket = ticket,
                Messages = messages,
                MessagesChanged = true
            };
        }

        public static async Task ReplyAsync(string ticketId, string message)
        {
            ValidateTicketId(ticketId);
            message = message.Trim();
            if (message.Length is < 1 or > MessageLimit)
                throw new ArgumentException($"返信は1～{MessageLimit}文字で入力してください。", nameof(message));

            var session = await GetSessionAsync();
            string ticketPath = $"{DocumentsUrl}/supportTickets/{ticketId}";
            string messagePath = $"{ticketPath}/messages/{Guid.NewGuid():N}";
            var ticketFields = new JsonObject
            {
                ["lastSender"] = StringValue("user")
            };
            var messageFields = new JsonObject
            {
                ["ownerUid"] = StringValue(session.UserId),
                ["sender"] = StringValue("user"),
                ["body"] = StringValue(message),
                ["discordNotified"] = new JsonObject { ["booleanValue"] = false }
            };

            await CommitAsync(session.IdToken, new JsonArray
            {
                BuildWrite(ticketPath, ticketFields,
                    new[] { "lastSender" }, new[] { "updatedAt", "lastUserMessageAt" }),
                BuildWrite(messagePath, messageFields, null,
                    new[] { "createdAt" }, mustNotExist: true)
            });
        }

        private static void ValidateNewTicket(string category, string subject, string message)
        {
            if (category is not ("bug" or "question" or "feature" or "other")
                || subject.Length is < 2 or > 120
                || message.Length is < 10 or > MessageLimit)
            {
                throw new ArgumentException("問い合わせの種類・件名・内容を確認してください。");
            }
        }

        private static void ValidateTicketId(string ticketId)
        {
            if (string.IsNullOrWhiteSpace(ticketId)
                || ticketId.Length != 40
                || ticketId.Any(character => !Uri.IsHexDigit(character)))
            {
                throw new ArgumentException("問い合わせIDが正しくありません。", nameof(ticketId));
            }
        }

        private static async Task<FirebaseSession> GetSessionAsync()
        {
            await AuthLock.WaitAsync();
            try
            {
                if (_cachedSession is not null
                    && _cachedSession.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(2))
                    return _cachedSession;

                string? refreshToken = LoadRefreshToken();
                _cachedSession = string.IsNullOrEmpty(refreshToken)
                    ? await SignInAnonymouslyAsync()
                    : await RefreshSessionAsync(refreshToken);
                SaveRefreshToken(_cachedSession.RefreshToken);
                return _cachedSession;
            }
            finally
            {
                AuthLock.Release();
            }
        }

        private static async Task<FirebaseSession> SignInAnonymouslyAsync()
        {
            using var response = await SendJsonAsync(
                HttpMethod.Post,
                $"https://identitytoolkit.googleapis.com/v1/accounts:signUp?key={ApiKey}",
                new { returnSecureToken = true });
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            return new FirebaseSession(
                RequiredString(root, "idToken"),
                RequiredString(root, "refreshToken"),
                RequiredString(root, "localId"),
                DateTimeOffset.UtcNow.AddSeconds(ParseExpiry(root, "expiresIn")));
        }

        private static async Task<FirebaseSession> RefreshSessionAsync(string refreshToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://securetoken.googleapis.com/v1/token?key={ApiKey}")
            {
                Content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("grant_type", "refresh_token"),
                    new KeyValuePair<string, string>("refresh_token", refreshToken)
                })
            };
            using var response = await SendAsync(request);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            return new FirebaseSession(
                RequiredString(root, "id_token"),
                RequiredString(root, "refresh_token"),
                RequiredString(root, "user_id"),
                DateTimeOffset.UtcNow.AddSeconds(ParseExpiry(root, "expires_in")));
        }

        private static string? LoadRefreshToken()
        {
            var credential = new PasswordVault().RetrieveAll()
                .FirstOrDefault(item =>
                    item.Resource == VaultResource && item.UserName == VaultUsername);
            if (credential is null)
                return null;

            credential.RetrievePassword();
            return credential.Password;
        }

        private static void SaveRefreshToken(string refreshToken)
        {
            var vault = new PasswordVault();
            foreach (var credential in vault.RetrieveAll()
                         .Where(item => item.Resource == VaultResource
                             && item.UserName == VaultUsername))
                vault.Remove(credential);
            vault.Add(new PasswordCredential(VaultResource, VaultUsername, refreshToken));
        }

        private static async Task<JsonDocument> GetDocumentAsync(string idToken, string documentPath)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, documentPath);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", idToken);
            using var response = await SendAsync(request);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        }

        private static async Task<System.Collections.Generic.List<SupportTicketMessage>> GetMessagesAsync(
            string idToken, string userId, string ticketPath)
        {
            var query = new JsonObject
            {
                ["structuredQuery"] = new JsonObject
                {
                    ["from"] = new JsonArray(new JsonObject { ["collectionId"] = "messages" }),
                    ["where"] = new JsonObject
                    {
                        ["fieldFilter"] = new JsonObject
                        {
                            ["field"] = new JsonObject { ["fieldPath"] = "ownerUid" },
                            ["op"] = "EQUAL",
                            ["value"] = new JsonObject { ["stringValue"] = userId }
                        }
                    },
                    ["orderBy"] = new JsonArray(new JsonObject
                    {
                        ["field"] = new JsonObject { ["fieldPath"] = "createdAt" },
                        ["direction"] = "ASCENDING"
                    }),
                    ["limit"] = 200
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{ticketPath}:runQuery")
            {
                Content = JsonContent.Create(query)
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", idToken);
            using var response = await SendAsync(request);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException(
                    $"Firestore returned an unexpected message query response: {document.RootElement.ValueKind}.");

            var messages = new System.Collections.Generic.List<SupportTicketMessage>();
            foreach (var result in document.RootElement.EnumerateArray())
            {
                if (result.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException(
                        $"Firestore returned a message query item of type {result.ValueKind}, not Object.");
                if (!result.TryGetProperty("document", out var messageDocument))
                    continue;

                messages.Add(new SupportTicketMessage
                {
                    Id = GetDocumentId(messageDocument),
                    Sender = GetStringField(messageDocument, "sender"),
                    Body = GetStringField(messageDocument, "body"),
                    CreatedAt = GetTimestampField(messageDocument, "createdAt")
                });
            }
            return messages;
        }

        private static async Task CommitAsync(string idToken, JsonArray writes)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post, $"{DocumentsUrl}:commit")
            {
                Content = JsonContent.Create(new JsonObject { ["writes"] = writes })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", idToken);
            using var response = await SendAsync(request);
        }

        private static JsonObject BuildWrite(
            string documentPath,
            JsonObject fields,
            string[]? updateMask,
            string[] timestampFields,
            bool mustNotExist = false)
        {
            var write = new JsonObject
            {
                ["update"] = new JsonObject
                {
                    ["name"] = ToDocumentResourceName(documentPath),
                    ["fields"] = fields
                }
            };
            if (mustNotExist)
                write["currentDocument"] = new JsonObject { ["exists"] = false };
            if (updateMask is { Length: > 0 })
            {
                var mask = new JsonArray();
                foreach (string field in updateMask)
                    mask.Add(field);
                write["updateMask"] = new JsonObject { ["fieldPaths"] = mask };
            }
            if (timestampFields.Length > 0)
            {
                var transforms = new JsonArray();
                foreach (string field in timestampFields)
                {
                    transforms.Add(new JsonObject
                    {
                        ["fieldPath"] = field,
                        ["setToServerValue"] = "REQUEST_TIME"
                    });
                }
                write["updateTransforms"] = transforms;
            }
            return write;
        }

        private static string ToDocumentResourceName(string documentUrl)
        {
            string documentsPath = new Uri(DocumentsUrl).AbsolutePath;
            var uri = new Uri(documentUrl);
            if (!uri.AbsolutePath.StartsWith(documentsPath + "/", StringComparison.Ordinal))
                throw new ArgumentException("Firestore document URL is outside the configured project.", nameof(documentUrl));

            return DocumentsResourceName + uri.AbsolutePath[documentsPath.Length..];
        }

        private static JsonObject StringValue(string value) =>
            new() { ["stringValue"] = value };

        private static SupportTicketReference ParseTicket(string id, JsonElement document)
        {
            return new SupportTicketReference
            {
                TicketId = id,
                Category = GetStringField(document, "category"),
                Subject = GetStringField(document, "subject"),
                Status = GetStringField(document, "status"),
                CreatedAt = GetTimestampField(document, "createdAt")
                    ?? throw new InvalidDataException("問い合わせの作成日時が見つかりません。"),
                UpdatedAt = GetTimestampField(document, "updatedAt")
                    ?? throw new InvalidDataException("問い合わせの更新日時が見つかりません。")
            };
        }

        private static string GetDocumentId(JsonElement document)
        {
            string name = RequiredString(document, "name");
            return name[(name.LastIndexOf('/') + 1)..];
        }

        private static string GetStringField(JsonElement document, string fieldName)
        {
            if (!document.TryGetProperty("fields", out var fields)
                || !fields.TryGetProperty(fieldName, out var field)
                || !field.TryGetProperty("stringValue", out var value))
                return "";
            return value.GetString() ?? "";
        }

        private static DateTime? GetTimestampField(JsonElement document, string fieldName)
        {
            if (!document.TryGetProperty("fields", out var fields)
                || !fields.TryGetProperty(fieldName, out var field)
                || !field.TryGetProperty("timestampValue", out var value))
                return null;
            if (!DateTime.TryParse(
                    value.GetString(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var timestamp))
                throw new InvalidDataException($"問い合わせの日時フィールド '{fieldName}' が正しくありません。");
            return timestamp;
        }

        private static async Task<HttpResponseMessage> SendJsonAsync(
            HttpMethod method, string url, object body)
        {
            using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
            return await SendAsync(request);
        }

        private static async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
        {
            var response = await Http.SendAsync(request);
            if (response.IsSuccessStatusCode)
                return response;

            string content = await response.Content.ReadAsStringAsync();
            var statusCode = response.StatusCode;
            string message = ExtractErrorMessage(content, statusCode);
            response.Dispose();
            if (message == "OPERATION_NOT_ALLOWED")
                throw new InvalidOperationException(
                    "Firebase Consoleで匿名ログインを有効にしてください。");
            if (message is "INVALID_REFRESH_TOKEN" or "USER_NOT_FOUND" or "TOKEN_EXPIRED")
                throw new InvalidOperationException(
                    "保存済みの問い合わせアカウントを復元できません。問い合わせ履歴にアクセスできません。");
            throw new HttpRequestException(message, null, statusCode);
        }

        private static string ExtractErrorMessage(string content, System.Net.HttpStatusCode statusCode)
        {
            try
            {
                using var document = JsonDocument.Parse(content);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("error", out var error))
                {
                    string? message = GetErrorMessage(error);
                    if (message is not null)
                        return message;
                }

                if (root.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in root.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object
                            && item.TryGetProperty("error", out error))
                        {
                            string? message = GetErrorMessage(error);
                            if (message is not null)
                                return message;
                        }
                    }
                }

                if (root.ValueKind != JsonValueKind.Object)
                    return $"Firebase request failed with HTTP {(int)statusCode}; response type was {root.ValueKind}.";
            }
            catch (JsonException)
            {
                return "Firebase returned an invalid response.";
            }
            return $"Firebase request failed with HTTP {(int)statusCode}.";
        }

        private static string? GetErrorMessage(JsonElement error)
        {
            if (error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.String)
                return message.GetString();
            if (error.ValueKind == JsonValueKind.String)
                return error.GetString();
            return null;
        }

        private static string RequiredString(JsonElement element, string propertyName)
        {
            if (element.TryGetProperty(propertyName, out var value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrEmpty(value.GetString()))
                return value.GetString()!;
            throw new InvalidDataException($"Firebase response is missing '{propertyName}'.");
        }

        private static int ParseExpiry(JsonElement root, string propertyName)
        {
            string value = RequiredString(root, propertyName);
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds)
                && seconds > 0)
                return seconds;
            throw new InvalidDataException("Firebase returned an invalid token expiry.");
        }

        private sealed record FirebaseSession(
            string IdToken,
            string RefreshToken,
            string UserId,
            DateTimeOffset ExpiresAt);
    }
}
