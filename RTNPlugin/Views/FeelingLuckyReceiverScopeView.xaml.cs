using SimulcastUtility.Core.Enums;
using SimulcastUtility.Core.Models;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RTNPlugin.Views
{
    /// <summary>
    /// A plugin-owned modal body. Its TaskCompletionSource lets the coordinator await user input without
    /// blocking the dispatcher, while Cancel gives DisableAsync a deterministic way to release the waiter.
    /// </summary>
    public partial class FeelingLuckyReceiverScopeView : UserControl
    {
        private readonly Dictionary<Guid, CheckBox> _receiverCheckBoxes = new();
        private readonly TaskCompletionSource<bool> _completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> Completion => _completionSource.Task;

        public IReadOnlyCollection<Guid> SelectedReceiverIds => _receiverCheckBoxes.Where(pair => pair.Value.IsChecked == true).Select(pair => pair.Key).ToArray();

        public FeelingLuckyReceiverScopeView(IReadOnlyList<Receiver> receivers, IReadOnlySet<Guid> selectedReceiverIds)
        {
            InitializeComponent();

            foreach (Receiver receiver in receivers)
                AddReceiver(receiver, selectedReceiverIds.Contains(receiver.Id));

            if (receivers.Count == 0)
            {
                ReceiverListPanel.Children.Add(new TextBlock
                {
                    Margin = new Thickness(10, 16, 10, 16),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Foreground = System.Windows.Application.Current.TryFindResource("SecondaryTextBrush") as System.Windows.Media.Brush,
                    Text = "No receivers are configured."
                });
            }

            UpdateSelectionSummary();
        }

        public void Cancel()
        {
            _completionSource.TrySetResult(false);
        }

        private void AddReceiver(Receiver receiver, bool isSelected)
        {
            bool isOnline = receiver.ConnectionStatus == ReceiverConnectionStatus.Online;
            TextBlock nameTextBlock = new() { FontWeight = FontWeights.SemiBold, Text = receiver.Configuration.Name };
            TextBlock statusTextBlock = new()
            {
                Margin = new Thickness(0, 3, 0, 0),
                FontSize = 11,
                Foreground = System.Windows.Application.Current.TryFindResource("SecondaryTextBrush") as System.Windows.Media.Brush,
                Text = $"{receiver.Configuration.IpAddress}  •  {receiver.ConnectionStatus}"
            };
            StackPanel receiverContent = new();
            receiverContent.Children.Add(nameTextBlock);
            receiverContent.Children.Add(statusTextBlock);
            CheckBox checkBox = new()
            {
                Content = receiverContent,
                IsChecked = isOnline && isSelected,
                IsEnabled = isOnline,
                Margin = new Thickness(4, 2, 4, 2),
                Padding = new Thickness(10),
                Style = System.Windows.Application.Current.TryFindResource("ModernCheckBoxStyle") as Style,
                ToolTip = isOnline ? "Include this receiver in the occupied-channel scope." : "Offline receivers cannot be included in the Feeling Lucky scope."
            };
            checkBox.Checked += ReceiverCheckBoxChanged;
            checkBox.Unchecked += ReceiverCheckBoxChanged;
            _receiverCheckBoxes.Add(receiver.Id, checkBox);
            ReceiverListPanel.Children.Add(checkBox);
        }

        private void ReceiverCheckBoxChanged(object sender, RoutedEventArgs e)
        {
            UpdateSelectionSummary();
        }

        private void SelectAllButton_Click(object sender, RoutedEventArgs e)
        {
            foreach (CheckBox checkBox in _receiverCheckBoxes.Values.Where(checkBox => checkBox.IsEnabled))
                checkBox.IsChecked = true;
        }

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            foreach (CheckBox checkBox in _receiverCheckBoxes.Values)
                checkBox.IsChecked = false;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Cancel();
        }

        private void SubmitButton_Click(object sender, RoutedEventArgs e)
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

        private void UpdateSelectionSummary()
        {
            int selectedCount = _receiverCheckBoxes.Values.Count(checkBox => checkBox.IsChecked == true);
            SelectionSummaryTextBlock.Text = $"{selectedCount} of {_receiverCheckBoxes.Count} selected";
        }
    }
}
