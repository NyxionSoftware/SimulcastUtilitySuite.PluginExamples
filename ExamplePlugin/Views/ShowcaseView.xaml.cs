using ExamplePlugin.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ExamplePlugin.Views
{
    public partial class ShowcaseView : UserControl
    {
        private readonly ShowcaseViewModel _viewModel;
        private ShowcaseSettingsView? _settingsView;

        public ShowcaseView(ShowcaseViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private async void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            if (_settingsView is not null)
                return;

            ShowcaseSettingsView settingsView = new(_viewModel.PluginSettings);
            _settingsView = settingsView;
            Grid.SetRowSpan(settingsView, 3);
            Panel.SetZIndex(settingsView, 10000);
            RootGrid.Children.Add(settingsView);
            bool wasSaved = await settingsView.Completion;

            if (wasSaved)
            {
                settingsView.ApplyTo(_viewModel.PluginSettings);
                await _viewModel.SaveSettingsAsync();
            }

            RootGrid.Children.Remove(settingsView);
            _settingsView = null;
        }

        public void CloseSettingsModal()
        {
            _settingsView?.Cancel();
        }

        private void ReceiverGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            DependencyObject? source = e.OriginalSource as DependencyObject;

            while (source is not null && source is not DataGridRow)
                source = VisualTreeHelper.GetParent(source);

            if (source is not DataGridRow row)
                return;

            row.IsSelected = true;
            ReceiverGrid.SelectedItem = row.Item;
        }
    }
}
