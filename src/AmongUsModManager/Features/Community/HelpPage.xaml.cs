using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using AmongUsModManager.Models.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AmongUsModManager.Pages
{
    public sealed partial class HelpPage : Page
    {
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
                var topics = JsonSerializer.Deserialize<List<HelpTopic>>(json);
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
