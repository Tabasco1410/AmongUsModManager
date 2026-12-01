using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Text.Json;
using AmongUsModManager.Models.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace AmongUsModManager.Pages
{
    public sealed partial class HelpPage : Page
    {
        private static readonly Regex LinkPattern =
            new Regex(@"\[([^\]]+)\]\(([^)]+)\)", RegexOptions.Compiled);
        private static readonly HashSet<string> InternalPages = new(StringComparer.OrdinalIgnoreCase)
        {
            "Home", "ModInstall", "Library", "Notification", "Contact", "Help",
            "Version", "DataManagement", "ConflictCheck", "About", "Account", "Settings"
        };
        private static readonly ConditionalWeakTable<Hyperlink, HelpLinkTarget> LinkTargets = new();

        private readonly List<HelpTopic> _allTopics = new();
        public ObservableCollection<HelpTopic> Topics { get; } = new();

        public HelpPage()
        {
            InitializeComponent();
            ApplyStrings();
            LocalizationService.LanguageChanged += ApplyStrings;
            Unloaded += (_, _) => LocalizationService.LanguageChanged -= ApplyStrings;
            LoadQuestions();
        }

        private void ApplyStrings()
        {
            HelpPageTitle.Text = LocalizationService.Get("Help_Title");
            HelpPageSubtitle.Text = LocalizationService.Get("Help_Subtitle");
            HelpSearchBox.PlaceholderText = LocalizationService.Get("Help_SearchPlaceholder");
            HelpNoResultsText.Text = LocalizationService.Get("Help_NoResults");
            HelpLoadErrorBar.Message = LocalizationService.Get("Help_LoadError");
            ApplySearchFilter();
        }

        private void LoadQuestions()
        {
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Resources", "HelpQuestions.json");
                string json = File.ReadAllText(path);
                var topics = JsonSerializer.Deserialize<List<HelpTopic>>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (topics == null)
                    throw new InvalidDataException("Help question data was empty.");

                _allTopics.AddRange(topics);
                ApplySearchFilter();
            }
            catch (Exception ex)
            {
                LogService.Error("HelpPage", "ヘルプの質問データを読み込めませんでした", ex);
                HelpLoadErrorBar.IsOpen = true;
            }
        }

        private void HelpSearchBox_TextChanged(object sender, TextChangedEventArgs e)
            => ApplySearchFilter();

        private void HelpRichTextBlock_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is not RichTextBlock textBlock ||
                textBlock.DataContext is not HelpQuestion question)
                return;

            string text = textBlock.Tag?.ToString() == "Answer"
                ? question.AnswerText
                : question.Question;
            textBlock.Blocks.Clear();

            var paragraph = new Paragraph { Margin = new Thickness(0) };
            int position = 0;
            foreach (Match match in LinkPattern.Matches(text))
            {
                if (!TryValidateHelpLink(match.Groups[2].Value, out string target))
                    continue;

                AddPlainText(paragraph, text.Substring(position, match.Index - position));
                var link = new Hyperlink();
                LinkTargets.Add(link, new HelpLinkTarget(target));
                AddPlainText(link, match.Groups[1].Value);
                link.Click += HelpLink_Click;
                paragraph.Inlines.Add(link);
                position = match.Index + match.Length;
            }

            AddPlainText(paragraph, text.Substring(position));
            textBlock.Blocks.Add(paragraph);
        }

        private static bool TryValidateHelpLink(string rawTarget, out string target)
        {
            target = rawTarget.Trim();
            if (target.StartsWith("app:", StringComparison.OrdinalIgnoreCase))
                return InternalPages.Contains(target.Substring(4));

            return Uri.TryCreate(target, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps;
        }

        private static void AddPlainText(Paragraph paragraph, string text)
            => AddPlainText(paragraph.Inlines, text);

        private static void AddPlainText(Hyperlink hyperlink, string text)
            => AddPlainText(hyperlink.Inlines, text);

        private static void AddPlainText(InlineCollection inlines, string text)
        {
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = i == 0 ? lines[i] : lines[i].TrimStart('\r');
                if (line.Length > 0)
                    inlines.Add(new Run { Text = line });
                if (i < lines.Length - 1)
                    inlines.Add(new LineBreak());
            }
        }

        private async void HelpLink_Click(Hyperlink sender, HyperlinkClickEventArgs e)
        {
            if (!LinkTargets.TryGetValue(sender, out var linkTarget))
                return;
            string target = linkTarget.Value;

            if (target.StartsWith("app:", StringComparison.OrdinalIgnoreCase))
            {
                string page = target.Substring(4);
                if (InternalPages.Contains(page) && App.MainWindowInstance is MainWindow mainWindow)
                    mainWindow.NavigateToHelpTarget(page);
                return;
            }

            if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return;

            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                LogService.Error("HelpPage", $"ヘルプ外部リンクを開けませんでした: {uri}", ex);
                await new ContentDialog
                {
                    Title = LocalizationService.Get("Common_Error"),
                    Content = ex.Message,
                    CloseButtonText = "OK",
                    XamlRoot = XamlRoot
                }.ShowAsync();
            }
        }

        private sealed class HelpLinkTarget
        {
            public string Value { get; }
            public HelpLinkTarget(string value) => Value = value;
        }

        private void ApplySearchFilter()
        {
            string query = HelpSearchBox.Text?.Trim() ?? string.Empty;
            Topics.Clear();

            foreach (var topic in _allTopics)
            {
                var matches = string.IsNullOrEmpty(query)
                    ? topic.Questions
                    : topic.Questions
                        .Where(question => question.Question.Contains(query, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                if (matches.Count == 0)
                    continue;

                Topics.Add(new HelpTopic
                {
                    Id = topic.Id,
                    Title = topic.Title,
                    Questions = matches
                });
            }

            HelpNoResultsText.Visibility = Topics.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    public sealed class HelpTopic
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public List<HelpQuestion> Questions { get; set; } = new();
    }

    public sealed class HelpQuestion
    {
        public string Id { get; set; } = "";
        public string Question { get; set; } = "";
        public string Answer { get; set; } = "";

        public string AnswerText => string.IsNullOrWhiteSpace(Answer)
            ? LocalizationService.Get("Help_AnswerPlaceholder")
            : Answer;
    }
}
