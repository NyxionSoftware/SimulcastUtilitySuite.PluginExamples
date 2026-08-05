using ExamplePlugin.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ExamplePlugin.Views
{
    public partial class ShowcaseView : UserControl
    {
        public ShowcaseView(ShowcaseViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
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
