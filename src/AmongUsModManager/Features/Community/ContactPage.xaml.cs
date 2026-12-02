using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using AmongUsModManager.Models;
using AmongUsModManager.Models.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AmongUsModManager.Pages
{
    public sealed partial class ContactPage : Page
    {
        private readonly ObservableCollection<SupportTicketReference> _tickets = new();
        private readonly DispatcherTimer _refreshTimer = new();
        private bool _isRefreshing;
        private string? _selectedThreadId;
        private DateTime? _lastThreadUpdatedAt;

        public ContactPage()
        {
            InitializeComponent();
            ApplyStrings();
            LocalizationService.LanguageChanged += ApplyStrings;
            Unloaded += ContactPage_Unloaded;
            Loaded += ContactPage_Loaded;

            TicketsList.ItemsSource = _tickets;
            _refreshTimer.Interval = TimeSpan.FromMinutes(5);
            _refreshTimer.Tick += async (_, _) => await RefreshSelectedThreadAsync(showStatus: false);
        }

        private void ApplyStrings()
        {
            ContactPageTitle.Text = LocalizationService.Get("Contact_Title");
            ContactIntro.Text = LocalizationService.Get("Contact_Intro");
            PrivacyInfoBar.Message = LocalizationService.Get("Contact_Privacy");
            MyTicketsTitle.Text = LocalizationService.Get("Contact_MyTickets");
            RefreshTicketsButton.Content = LocalizationService.Get("Contact_Refresh");
            NewTicketButton.Content = LocalizationService.Get("Contact_NewTicketButton");
            SendReplyButton.Content = LocalizationService.Get("Contact_SendReply");
            ReplyBox.PlaceholderText = LocalizationService.Get("Contact_Reply");
            UpdateEmptyThreadText();
        }

        private void ContactPage_Loaded(object sender, RoutedEventArgs e)
        {
            LoadSavedTickets();
            _refreshTimer.Start();
        }

        private void ContactPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _refreshTimer.Stop();
            LocalizationService.LanguageChanged -= ApplyStrings;
        }

        private void LoadSavedTickets()
        {
            _tickets.Clear();
            var savedTickets = ConfigService.Load().SupportTickets ?? new();
            foreach (var ticket in savedTickets.OrderByDescending(item => item.UpdatedAt))
                _tickets.Add(ticket);

            UpdateEmptyThreadText();
            if (_tickets.Count > 0)
                TicketsList.SelectedIndex = 0;
            else
                ShowEmptyThread();
        }

        private async void NewTicket_Click(object sender, RoutedEventArgs e)
        {
            var categoryBox = new ComboBox
            {
                PlaceholderText = LocalizationService.Get("Contact_Category"),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            categoryBox.Items.Add(new ComboBoxItem
            {
                Tag = "bug",
                Content = LocalizationService.Get("Contact_CategoryBug")
            });
            categoryBox.Items.Add(new ComboBoxItem
            {
                Tag = "question",
                Content = LocalizationService.Get("Contact_CategoryQuestion")
            });
            categoryBox.Items.Add(new ComboBoxItem
            {
                Tag = "feature",
                Content = LocalizationService.Get("Contact_CategoryFeature")
            });
            categoryBox.Items.Add(new ComboBoxItem
            {
                Tag = "other",
                Content = LocalizationService.Get("Contact_CategoryOther")
            });

            var subjectBox = new TextBox
            {
                PlaceholderText = LocalizationService.Get("Contact_Subject"),
                MaxLength = 120
            };
            var messageBox = new TextBox
            {
                PlaceholderText = LocalizationService.Get("Contact_Message"),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 130,
                MaxLength = 5000
            };
            var statusText = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap
            };
            var content = new StackPanel { Spacing = 12, Width = 560 };
            content.Children.Add(categoryBox);
            content.Children.Add(subjectBox);
            content.Children.Add(messageBox);
            content.Children.Add(statusText);

            var dialog = new ContentDialog
            {
                Title = LocalizationService.Get("Contact_NewTicket"),
                Content = content,
                PrimaryButtonText = LocalizationService.Get("Contact_Submit"),
                CloseButtonText = LocalizationService.Get("Common_Cancel"),
                DefaultButton = ContentDialogButton.Primary,
                MaxWidth = 680,
                XamlRoot = XamlRoot
            };
            dialog.PrimaryButtonClick += (_, args) =>
            {
                string category = (categoryBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
                if (string.IsNullOrEmpty(category) || subjectBox.Text.Trim().Length < 2
                    || messageBox.Text.Trim().Length < 10)
                {
                    statusText.Text = LocalizationService.Get("Contact_ValidationError");
                    args.Cancel = true;
                }
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;

            string selectedCategory = (categoryBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            string selectedSubject = subjectBox.Text.Trim();
            string selectedMessage = messageBox.Text.Trim();
            NewTicketButton.IsEnabled = false;
            try
            {
                var created = await SupportService.CreateTicketAsync(
                    selectedCategory, selectedSubject, selectedMessage);
                var ticket = new SupportTicketReference
                {
                    TicketId = created.TicketId,
                    Category = selectedCategory,
                    Subject = selectedSubject,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                var config = ConfigService.Load();
                config.SupportTickets ??= new();
                config.SupportTickets.Insert(0, ticket);
                ConfigService.Save(config);

                _tickets.Insert(0, ticket);
                TicketsList.SelectedItem = ticket;
                ThreadStatusText.Text = LocalizationService.Get("Contact_SendSuccess");
            }
            catch (Exception ex)
            {
                LogService.Error("ContactPage", "お問い合わせを送信できませんでした", ex);
                ThreadStatusText.Text = string.Format(
                    LocalizationService.Get("Contact_SendError"), ex.Message);
            }
            finally
            {
                NewTicketButton.IsEnabled = true;
            }
        }

        private async void TicketsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ThreadStatusText.Text = "";
            ReplyBox.Text = "";
            if (TicketsList.SelectedItem is not SupportTicketReference)
            {
                ShowEmptyThread();
                return;
            }

            _selectedThreadId = ((SupportTicketReference)TicketsList.SelectedItem).TicketId;
            _lastThreadUpdatedAt = null;
            EmptyThreadPanel.Visibility = Visibility.Collapsed;
            SelectedThreadPanel.Visibility = Visibility.Visible;
            await RefreshSelectedThreadAsync(showStatus: true);
        }

        private async void RefreshTickets_Click(object sender, RoutedEventArgs e)
        {
            await RefreshSelectedThreadAsync(showStatus: true, forceMessages: true);
        }

        private async Task RefreshSelectedThreadAsync(bool showStatus, bool forceMessages = false)
        {
            if (_isRefreshing || TicketsList.SelectedItem is not SupportTicketReference ticket)
                return;

            _isRefreshing = true;
            RefreshTicketsButton.IsEnabled = false;
            try
            {
                DateTime? lastKnownUpdatedAt = _selectedThreadId == ticket.TicketId
                    ? _lastThreadUpdatedAt
                    : null;
                var thread = await SupportService.GetThreadAsync(
                    ticket.TicketId, lastKnownUpdatedAt, forceRefresh: forceMessages);
                if (TicketsList.SelectedItem is not SupportTicketReference selected
                    || selected.TicketId != ticket.TicketId)
                    return;

                ticket.Status = thread.Ticket.Status;
                ticket.UpdatedAt = thread.Ticket.UpdatedAt;
                if (thread.MessagesChanged)
                    MessagesList.ItemsSource = thread.Messages;
                SelectedTicketText.Text = ticket.Subject;
                SelectedTicketIdText.Text =
                    $"{LocalizationService.Get("Contact_TicketId")}: {ticket.TicketId}";
                EmptyThreadPanel.Visibility = Visibility.Collapsed;
                SelectedThreadPanel.Visibility = Visibility.Visible;
                _selectedThreadId = ticket.TicketId;
                _lastThreadUpdatedAt = ticket.UpdatedAt;
                if (thread.MessagesChanged && thread.Messages.Count > 0)
                    MessagesList.ScrollIntoView(thread.Messages[^1]);
                ThreadStatusText.Text = "";
                SaveTicketMetadata(ticket);
            }
            catch (Exception ex)
            {
                LogService.Error("ContactPage", "問い合わせの返信を読み込めませんでした", ex);
                if (showStatus
                    && TicketsList.SelectedItem is SupportTicketReference current
                    && current.TicketId == ticket.TicketId)
                    ThreadStatusText.Text = string.Format(
                        LocalizationService.Get("Contact_LoadError"), ex.Message);
            }
            finally
            {
                RefreshTicketsButton.IsEnabled = true;
                _isRefreshing = false;
                if (TicketsList.SelectedItem is SupportTicketReference current
                    && current.TicketId != ticket.TicketId)
                    _ = RefreshSelectedThreadAsync(showStatus: false);
            }
        }

        private async void SendReply_Click(object sender, RoutedEventArgs e)
        {
            if (TicketsList.SelectedItem is not SupportTicketReference ticket)
                return;

            string message = ReplyBox.Text.Trim();
            if (message.Length == 0)
            {
                ThreadStatusText.Text = LocalizationService.Get("Contact_ValidationError");
                return;
            }

            SendReplyButton.IsEnabled = false;
            ThreadStatusText.Text = "";
            try
            {
                await SupportService.ReplyAsync(ticket.TicketId, message);
                ReplyBox.Text = "";
                ThreadStatusText.Text = LocalizationService.Get("Contact_ReplySuccess");
                await RefreshSelectedThreadAsync(showStatus: true, forceMessages: true);
            }
            catch (Exception ex)
            {
                LogService.Error("ContactPage", "問い合わせへの返信を送信できませんでした", ex);
                ThreadStatusText.Text = string.Format(
                    LocalizationService.Get("Contact_ReplyError"), ex.Message);
            }
            finally
            {
                SendReplyButton.IsEnabled = true;
            }
        }

        private void ShowEmptyThread()
        {
            SelectedThreadPanel.Visibility = Visibility.Collapsed;
            EmptyThreadPanel.Visibility = Visibility.Visible;
            MessagesList.ItemsSource = null;
            UpdateEmptyThreadText();
        }

        private void UpdateEmptyThreadText()
        {
            NoTicketsText.Text = LocalizationService.Get(
                _tickets.Count == 0 ? "Contact_NoTickets" : "Contact_NoSelection");
        }

        private static void SaveTicketMetadata(SupportTicketReference ticket)
        {
            var config = ConfigService.Load();
            var saved = config.SupportTickets?.FirstOrDefault(item => item.TicketId == ticket.TicketId);
            if (saved == null)
                return;
            if (saved.Status == ticket.Status && saved.UpdatedAt == ticket.UpdatedAt)
                return;
            saved.Status = ticket.Status;
            saved.UpdatedAt = ticket.UpdatedAt;
            ConfigService.Save(config);
        }
    }
}
