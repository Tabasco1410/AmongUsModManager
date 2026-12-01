using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using AmongUsModManager.Models.Services;

namespace AmongUsModManager.Pages
{
    public sealed partial class DebugConsoleWindow : Window
    {
        private readonly List<object> _allEntries = new();
        private int _visibleCount;
#if DEBUG
        private readonly HashSet<int> _seenSequences = new();
#endif

        public DebugConsoleWindow()
        {
            InitializeComponent();
            Title = "🛠 Debug Console";
#if DEBUG
            LogService.LogWritten += OnLogWritten;
            this.Closed += (_, _) => LogService.LogWritten -= OnLogWritten;
            foreach (var entry in LogService.GetCurrentSessionEntries())
                AddEntry(entry);
            RebuildDisplay();
#else
            this.Closed += (_, _) => { };
#endif
            UpdateStatus();
            this.Activated += OnFirstActivated;
        }

        private bool _setupDone = false;
        private void OnFirstActivated(object sender, WindowActivatedEventArgs e)
        {
            if (_setupDone) return;
            _setupDone = true;
            this.Activated -= OnFirstActivated;
            SetupWindow();
        }

        private void SetupWindow()
        {
            var appWindow = this.AppWindow;
            appWindow.Resize(new SizeInt32(900, 500));
            if (appWindow.Presenter is OverlappedPresenter p)
                p.IsAlwaysOnTop = true;
            var wa = DisplayArea.Primary.WorkArea;
            appWindow.Move(new PointInt32(wa.X + wa.Width - 910, wa.Y + wa.Height - 520));
        }

#if DEBUG
        private void OnLogWritten(LogService.LogEntry entry)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                AddEntry(entry);
                UpdateStatus();
            });
        }

        private void AddEntry(LogService.LogEntry entry)
        {
            if (!_seenSequences.Add(entry.Sequence))
                return;

            _allEntries.Add(entry);
            if (!IsVisible(entry.Level))
                return;

            AppendVisibleText(entry.Text);
            _visibleCount++;
        }
#endif

        private bool IsVisible(LogLevel level) => level switch
        {
            LogLevel.Trace => BtnTrace.IsChecked == true,
            LogLevel.Debug => BtnDebug.IsChecked == true,
            LogLevel.Info => BtnInfo.IsChecked == true,
            LogLevel.Warn => BtnWarn.IsChecked == true,
            LogLevel.Error => BtnError.IsChecked == true,
            _ => true
        };

        private void RebuildDisplay()
        {
#if DEBUG
            var visibleEntries = _allEntries.OfType<LogService.LogEntry>()
                .Where(entry => IsVisible(entry.Level))
                .ToList();
            _visibleCount = visibleEntries.Count;
            SetLogText(string.Join(Environment.NewLine, visibleEntries.Select(entry => entry.Text)));
#else
            _visibleCount = 0;
            SetLogText("");
#endif
            ScrollToBottom();
            UpdateStatus();
        }

        private void AppendVisibleText(string text)
        {
            int selectionStart = LogTextBox.SelectionStart;
            int selectionLength = LogTextBox.SelectionLength;
            bool keepSelection = selectionLength > 0 || BtnAutoScroll.IsChecked != true;
            string separator = LogTextBox.Text.Length == 0 ? "" : Environment.NewLine;
            LogTextBox.Text += separator + text;
            if (keepSelection)
                LogTextBox.Select(Math.Min(selectionStart, LogTextBox.Text.Length),
                    Math.Min(selectionLength, LogTextBox.Text.Length - Math.Min(selectionStart, LogTextBox.Text.Length)));
            else
                ScrollToBottom();
        }

        private void SetLogText(string text)
        {
            int selectionStart = LogTextBox.SelectionStart;
            int selectionLength = LogTextBox.SelectionLength;
            bool keepSelection = selectionLength > 0 || BtnAutoScroll.IsChecked != true;
            LogTextBox.Text = text;
            if (keepSelection)
                LogTextBox.Select(Math.Min(selectionStart, text.Length),
                    Math.Min(selectionLength, text.Length - Math.Min(selectionStart, text.Length)));
            else
                LogTextBox.Select(text.Length, 0);
        }

        private void ScrollToBottom()
        {
            if (BtnAutoScroll.IsChecked != true) return;

            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (LogTextBox.SelectionLength == 0)
                    LogTextBox.Select(LogTextBox.Text.Length, 0);
            });
        }

        private void UpdateStatus()
        {
            int total = _allEntries.Count;
            int shown = _visibleCount;
#if DEBUG
            int errors = _allEntries.OfType<LogService.LogEntry>().Count(e => e.Level == LogLevel.Error);
            int warns  = _allEntries.OfType<LogService.LogEntry>().Count(e => e.Level == LogLevel.Warn);
            CountText.Text  = $"  {shown} / {total} 件";
            StatusText.Text = errors > 0
                ? $"⛔ Error: {errors}  ⚠ Warn: {warns}  | Total: {total}"
                : warns > 0 ? $"⚠ Warn: {warns}  | Total: {total}" : $"✅ Total: {total}";
#else
            CountText.Text = $"  {shown} 件";
            StatusText.Text = $"Total: {shown}";
#endif
        }

        private void FilterChanged(object sender, RoutedEventArgs e) => RebuildDisplay();

        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(LogTextBox.Text);
            Clipboard.SetContent(dataPackage);
            StatusText.Text = $"Copied {_visibleCount} log entries";
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _allEntries.Clear();
            _visibleCount = 0;
#if DEBUG
            _seenSequences.Clear();
#endif
            LogTextBox.Text = "";
            UpdateStatus();
        }
    }
}
