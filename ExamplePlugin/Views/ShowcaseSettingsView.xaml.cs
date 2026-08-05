using ExamplePlugin.Settings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ExamplePlugin.Views
{
    public partial class ShowcaseSettingsView : UserControl
    {
        private static readonly string[] Demonstrations = { "Notifications", "Receiver Query", "Async Task", "Data Store", "Modal", "Themes", "Main Window" };
        private readonly Dictionary<string, CheckBox> _demonstrationCheckBoxes = new(StringComparer.OrdinalIgnoreCase);
        private readonly TaskCompletionSource<bool> _completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> Completion => _completionSource.Task;

        public ShowcaseSettingsView(ExamplePluginSettings settings)
        {
            InitializeComponent();
            DisplayNameTextBox.Text = settings.DisplayName;
            SampleNumberTextBox.Text = settings.SampleNumber.ToString();
            EnableGreetingCheckBox.IsChecked = settings.EnableGreeting;
            ConfirmRefreshCheckBox.IsChecked = settings.ConfirmReceiverRefresh;
            AccentComboBox.SelectedIndex = string.Equals(settings.PreferredAccent, "Sunset", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            foreach (string demonstration in Demonstrations)
            {
                CheckBox checkBox = new() { Content = demonstration, IsChecked = settings.EnabledDemonstrations.Contains(demonstration, StringComparer.OrdinalIgnoreCase), Margin = new Thickness(0, 0, 14, 8) };
                checkBox.SetResourceReference(StyleProperty, "ModernCheckBoxStyle");
                _demonstrationCheckBoxes.Add(demonstration, checkBox);
                DemonstrationsPanel.Children.Add(checkBox);
            }
        }

        public void ApplyTo(ExamplePluginSettings settings)
        {
            settings.DisplayName = DisplayNameTextBox.Text.Trim();
            settings.SampleNumber = int.TryParse(SampleNumberTextBox.Text, out int value) ? value : settings.SampleNumber;
            settings.EnableGreeting = EnableGreetingCheckBox.IsChecked == true;
            settings.ConfirmReceiverRefresh = ConfirmRefreshCheckBox.IsChecked == true;
            settings.PreferredAccent = AccentComboBox.SelectedItem is ComboBoxItem item ? item.Content?.ToString() ?? "Ocean" : "Ocean";
            settings.EnabledDemonstrations = _demonstrationCheckBoxes.Where(item => item.Value.IsChecked == true).Select(item => item.Key).ToList();
        }

        public void Cancel() => _completionSource.TrySetResult(false);
        private void SaveButton_Click(object sender, RoutedEventArgs e) => _completionSource.TrySetResult(true);
        private void CancelButton_Click(object sender, RoutedEventArgs e) => Cancel();
        private void SampleNumberTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsDigit);
        private void View_PreviewKeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; Cancel(); } }
    }
}
