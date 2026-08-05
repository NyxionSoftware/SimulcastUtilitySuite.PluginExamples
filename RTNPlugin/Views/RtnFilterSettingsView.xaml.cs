using RTNPlugin.Controls;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace RTNPlugin.Views
{
    /// <summary>
    /// Edits a temporary copy of the RTN filters and mirrors the host's side-by-side setting control.
    /// Values are applied only after Save Settings, so Cancel never mutates live configuration.
    /// </summary>
    public partial class RtnFilterSettingsView : UserControl
    {
        private readonly TaskCompletionSource<bool> _completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Point _dragStartPoint;
        private string? _draggedTitle;
        private ListBoxItem? _draggedContainer;
        private DragPreviewAdorner? _dragAdorner;
        private AdornerLayer? _adornerLayer;
        private ListBox? _highlightedDropList;

        public Task<bool> Completion => _completionSource.Task;

        public IReadOnlyList<string> FilterModes { get; } = new[] { "Off", "Blacklist", "Whitelist" };

        public ObservableCollection<string> AvailableTitles { get; } = new();

        public ObservableCollection<string> SelectedTitles { get; } = new();

        public string SelectedFilterMode { get; set; }

        public RtnFilterSettingsView(IReadOnlyList<string> eventTitles, string filterMode, IReadOnlyCollection<string> selectedTitles)
        {
            InitializeComponent();
            SelectedFilterMode = FilterModes.Contains(filterMode, StringComparer.OrdinalIgnoreCase) ? FilterModes.First(mode => string.Equals(mode, filterMode, StringComparison.OrdinalIgnoreCase)) : "Off";
            HashSet<string> selectedTitleSet = selectedTitles.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (string title in eventTitles.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(title => title))
            {
                if (selectedTitleSet.Contains(title))
                    SelectedTitles.Add(title);
                else
                    AvailableTitles.Add(title);
            }

            DataContext = this;
        }

        public void Cancel()
        {
            _completionSource.TrySetResult(false);
        }

        private void SettingOptionsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not ListBox listBox)
                return;

            _dragStartPoint = e.GetPosition(listBox);
            _draggedContainer = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
            _draggedTitle = _draggedContainer?.DataContext as string;
        }

        private void SettingOptionsList_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || sender is not ListBox listBox || _draggedTitle is null || _draggedContainer is null)
                return;

            Point currentPosition = e.GetPosition(listBox);

            if (Math.Abs(currentPosition.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(currentPosition.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            BeginDrag(_draggedContainer, e.GetPosition(_draggedContainer));

            try
            {
                DragDrop.DoDragDrop(listBox, new DataObject(typeof(string), _draggedTitle), DragDropEffects.Move);
            }
            finally
            {
                EndDrag();
            }
        }

        private void SettingOptionsList_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(typeof(string)) ? DragDropEffects.Move : DragDropEffects.None;

            if (sender is ListBox listBox && e.Effects == DragDropEffects.Move)
            {
                HighlightDropList(listBox);
                _dragAdorner?.UpdatePosition(e.GetPosition(this));
            }

            e.Handled = true;
        }

        private void SettingOptionsList_Drop(object sender, DragEventArgs e)
        {
            if (sender is not ListBox listBox || e.Data.GetData(typeof(string)) is not string title)
                return;

            bool moveToSelected = string.Equals(listBox.Tag?.ToString(), bool.TrueString, StringComparison.OrdinalIgnoreCase);
            MoveTitle(title, moveToSelected);
            HighlightDropList(null);
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }

        private void MoveTitle(string title, bool moveToSelected)
        {
            ObservableCollection<string> source = moveToSelected ? AvailableTitles : SelectedTitles;
            ObservableCollection<string> destination = moveToSelected ? SelectedTitles : AvailableTitles;

            if (!source.Remove(title))
                return;

            int insertionIndex = 0;

            while (insertionIndex < destination.Count && string.Compare(destination[insertionIndex], title, StringComparison.OrdinalIgnoreCase) < 0)
                insertionIndex++;

            destination.Insert(insertionIndex, title);
        }

        private void BeginDrag(ListBoxItem draggedContainer, Point grabOffset)
        {
            _adornerLayer = AdornerLayer.GetAdornerLayer(this);

            if (_adornerLayer is not null)
            {
                _dragAdorner = new DragPreviewAdorner(this, draggedContainer, grabOffset);
                _adornerLayer.Add(_dragAdorner);
                _dragAdorner.UpdatePosition(Mouse.GetPosition(this));
            }

            draggedContainer.Opacity = 0.2;
        }

        private void EndDrag()
        {
            if (_adornerLayer is not null && _dragAdorner is not null)
                _adornerLayer.Remove(_dragAdorner);

            if (_draggedContainer is not null)
                _draggedContainer.Opacity = 1;

            HighlightDropList(null);
            _dragAdorner = null;
            _adornerLayer = null;
            _draggedContainer = null;
            _draggedTitle = null;
        }

        private void HighlightDropList(ListBox? listBox)
        {
            if (_highlightedDropList is not null && !ReferenceEquals(_highlightedDropList, listBox))
                _highlightedDropList.ClearValue(BackgroundProperty);

            _highlightedDropList = listBox;

            if (listBox is not null)
                listBox.Background = (Brush)FindResource("AccentMutedBrush");
        }

        private static TElement? FindAncestor<TElement>(DependencyObject? element) where TElement : DependencyObject
        {
            while (element is not null)
            {
                if (element is TElement match)
                    return match;

                element = VisualTreeHelper.GetParent(element);
            }

            return null;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Cancel();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            _completionSource.TrySetResult(true);
        }

        private void View_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
                return;

            e.Handled = true;
            Cancel();
        }
    }
}
