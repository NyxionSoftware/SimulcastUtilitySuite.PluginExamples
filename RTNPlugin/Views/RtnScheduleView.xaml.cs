using RTNPlugin.Models;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RTNPlugin.Views
{
    /// <summary>
    /// Keeps presentation-only concerns in the view. Host operations are delegated back to the plugin,
    /// preventing the WPF control from retaining IPluginContext after it is removed.
    /// </summary>
    public partial class RtnScheduleView : UserControl
    {
        private readonly Func<bool, CancellationToken, Task<IReadOnlyList<RtnScheduleEntry>>> _loadScheduleAsync;
        private readonly Func<RtnScheduleEntry, Task> _setChannelAsync;
        private readonly Func<Task> _showSettingsAsync;
        private bool _hasLoaded;

        public RtnScheduleView(Func<bool, CancellationToken, Task<IReadOnlyList<RtnScheduleEntry>>> loadScheduleAsync, Func<RtnScheduleEntry, Task> setChannelAsync, Func<Task> showSettingsAsync)
        {
            InitializeComponent();
            _loadScheduleAsync = loadScheduleAsync;
            _setChannelAsync = setChannelAsync;
            _showSettingsAsync = showSettingsAsync;
            DataContext = this;
        }

        public ObservableCollection<RtnScheduleEntry> Entries { get; } = new();

        public void SetEntries(IReadOnlyList<RtnScheduleEntry> entries)
        {
            Entries.Clear();

            foreach (RtnScheduleEntry entry in entries)
                Entries.Add(entry);
        }

        private async void View_Loaded(object sender, RoutedEventArgs e)
        {
            if (_hasLoaded)
                return;

            _hasLoaded = true;
            await LoadScheduleAsync(forceRefresh: false);
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadScheduleAsync(forceRefresh: true);
        }

        private async void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            await _showSettingsAsync();
        }

        private async Task LoadScheduleAsync(bool forceRefresh)
        {
            IReadOnlyList<RtnScheduleEntry> entries = await _loadScheduleAsync(forceRefresh, CancellationToken.None);
            SetEntries(entries);
        }

        private async void SetChannelMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (ScheduleGrid.SelectedItem is RtnScheduleEntry entry)
                await _setChannelAsync(entry);
        }

        private void CopyChannelMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (ScheduleGrid.SelectedItem is RtnScheduleEntry entry)
                Clipboard.SetText(entry.Channel.ToString());
        }

        private void CopyEventMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (ScheduleGrid.SelectedItem is RtnScheduleEntry entry)
                Clipboard.SetText(entry.EventName);
        }

        private void ScheduleGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            // WPF context menus do not automatically move DataGrid selection to the row under the pointer.
            // Select it first so every menu action targets exactly what the user right-clicked.
            DependencyObject? source = e.OriginalSource as DependencyObject;

            while (source is not null && source is not DataGridRow)
                source = VisualTreeHelper.GetParent(source);

            if (source is DataGridRow row)
                ScheduleGrid.SelectedItem = row.Item;
        }
    }
}
