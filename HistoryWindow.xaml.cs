using System.Windows;
using System.Windows.Controls;
using MYTLNTConnectivityTester.Models;

namespace MYTLNTConnectivityTester
{
    public partial class HistoryWindow : Window
    {
        private TestHistory _history;
        private readonly Action<string> _saveHistoryCallback;

        /// <summary>
        /// The raw input text from the selected session, if the user clicks Re-Test.
        /// Null if the window was closed without re-testing.
        /// </summary>
        public string? SelectedInputForRetest { get; private set; }

        public HistoryWindow(TestHistory history, Action<string> saveHistoryCallback)
        {
            InitializeComponent();
            _history = history;
            _saveHistoryCallback = saveHistoryCallback;
            LoadSessions();
        }

        private void LoadSessions()
        {
            // Show newest first
            var displayItems = _history.Sessions
                .OrderByDescending(s => s.Timestamp)
                .Select(s => new HistoryDisplayItem
                {
                    Session = s,
                    Timestamp = s.Timestamp,
                    TotalTests = s.TotalTests,
                    OpenCount = s.OpenCount,
                    ClosedCount = s.ClosedCount,
                    TimedOutCount = s.TimedOutCount,
                    InputPreview = s.RawInput.Replace("\r", "").Replace("\n", "  |  ")
                })
                .ToList();

            SessionsListBox.ItemsSource = displayItems;
        }

        private void SessionsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SessionsListBox.SelectedItem is HistoryDisplayItem item)
            {
                RetestButton.IsEnabled = true;
                DeleteButton.IsEnabled = true;
                DetailPanel.Visibility = Visibility.Visible;
                InputPreviewBox.Text = item.Session.RawInput;
            }
            else
            {
                RetestButton.IsEnabled = false;
                DeleteButton.IsEnabled = false;
                DetailPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void RetestButton_Click(object sender, RoutedEventArgs e)
        {
            if (SessionsListBox.SelectedItem is HistoryDisplayItem item)
            {
                SelectedInputForRetest = item.Session.RawInput;
                DialogResult = true;
                Close();
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (SessionsListBox.SelectedItem is HistoryDisplayItem item)
            {
                var result = MessageBox.Show(
                    $"Delete test session from {item.Timestamp:yyyy-MM-dd HH:mm:ss}?",
                    "Delete Session",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    _history.Sessions.Remove(item.Session);
                    _saveHistoryCallback(System.Text.Json.JsonSerializer.Serialize(_history,
                        new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                    LoadSessions();
                    DetailPanel.Visibility = Visibility.Collapsed;
                    RetestButton.IsEnabled = false;
                    DeleteButton.IsEnabled = false;
                }
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    /// <summary>
    /// Display model for the history list items.
    /// </summary>
    public class HistoryDisplayItem
    {
        public TestSession Session { get; set; } = null!;
        public DateTime Timestamp { get; set; }
        public int TotalTests { get; set; }
        public int OpenCount { get; set; }
        public int ClosedCount { get; set; }
        public int TimedOutCount { get; set; }
        public string InputPreview { get; set; } = string.Empty;
    }
}
