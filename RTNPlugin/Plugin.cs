using MahApps.Metro.IconPacks;
using Microsoft.Extensions.Logging;
using RTNPlugin.Models;
using RTNPlugin.Services;
using RTNPlugin.Settings;
using RTNPlugin.Views;
using SimulcastUtility.Application.Events;
using SimulcastUtility.Application.Protocol.Commands;
using SimulcastUtility.Application.Protocol.Payloads;
using SimulcastUtility.Core.Enums;
using SimulcastUtility.Core.Models;
using SimulcastUtility.Plugins.Interfaces;
using SimulcastUtility.Plugins.Models;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace RTNPlugin
{
    /// <summary>
    /// Coordinates the RTN features and owns every host event subscription and injected visual.
    /// Keeping ownership here makes DisableAsync deterministic and allows the collectible plugin
    /// load context to unload without retaining host controls or receiver services.
    /// </summary>
    public sealed class Plugin : ISimulcastPlugin, IPluginSettingsProvider
    {
        private readonly DispatcherTimer _displayTimer = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly HashSet<Guid> _feelingLuckyReceiverIds = new();
        private IPluginContext? _context;
        private RtnScheduleService? _scheduleService;
        private IReadOnlyList<RtnScheduleEntry> _schedule = Array.Empty<RtnScheduleEntry>();
        private Border? _scheduleCard;
        private Grid? _workspaceGrid;
        private FrameworkElement? _receiverActionsCard;
        private RowDefinition? _scheduleRow;
        private CheckBox? _overrideCheckBox;
        private TextBlock? _eventNameTextBlock;
        private TextBlock? _eventTimeTextBlock;
        private BindingBase? _eventNameBinding;
        private BindingBase? _eventTimeBinding;
        private ProgressBar? _eventProgressBar;
        private BindingBase? _eventProgressBinding;
        private RtnPluginSettings _settings = new();
        private Button? _feelingLuckyButton;
        private Grid? _feelingLuckyModalOverlay;
        private FeelingLuckyReceiverScopeView? _feelingLuckyScopeView;
        private Grid? _settingsModalOverlay;
        private RtnFilterSettingsView? _filterSettingsView;
        private bool _hasCustomFeelingLuckyScope;
        private Grid? _mainViewRoot;
        private Panel? _channelControlHost;
        private RtnScheduleView? _scheduleView;

        public IPluginInfo Info { get; } = new RtnPluginInfo();

        public object Settings => _settings;

        public Task InitializeAsync(IPluginContext pluginContext, CancellationToken cancellationToken = default)
        {
            _context = pluginContext;
            pluginContext.Logger.LogInformation("RTN Schedule initialized from {InstallationDirectory}", pluginContext.InstallationDirectory);
            return Task.CompletedTask;
        }

        public async Task EnableAsync(CancellationToken cancellationToken = default)
        {
            IPluginContext context = GetContext();
            context.Logger.LogInformation("RTN Schedule is enabling");
            _scheduleService = new RtnScheduleService();

            try
            {
                _schedule = await _scheduleService.GetTodayAsync(cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                await ShowNotificationAsync("RTN schedule unavailable", ex.Message, PluginNotificationSeverity.Error, cancellationToken);
            }

            await AttachUiAsync(cancellationToken);
            context.ReceiverManager.SelectedReceiverChanged += SelectedReceiverChanged;
            context.ReceiverCommandManager.ReceiverConnectionStatusChanged += ReceiverChanged;
            _displayTimer.Tick += DisplayTimerTick;
            _displayTimer.Start();
            context.Logger.LogInformation("RTN Schedule enabled and attached its receiver workspace features");
        }

        public Task DisableAsync(CancellationToken cancellationToken = default)
        {
            _context?.Logger.LogInformation("RTN Schedule is disabling and releasing its host UI references");
            if (_context is not null)
            {
                _context.ReceiverManager.SelectedReceiverChanged -= SelectedReceiverChanged;
                _context.ReceiverCommandManager.ReceiverConnectionStatusChanged -= ReceiverChanged;
            }

            _displayTimer.Stop();
            _displayTimer.Tick -= DisplayTimerTick;
            CleanupUi();
            _scheduleService?.Dispose();
            _scheduleService = null;
            _schedule = Array.Empty<RtnScheduleEntry>();
            return Task.CompletedTask;
        }

        public Task HandleApplicationArgumentsAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        private async Task AttachUiAsync(CancellationToken cancellationToken)
        {
            IPluginContext context = GetContext();
            _mainViewRoot = await context.UiManager.FindElementAsync<Grid>(Info.PluginIdentifier, "MainViewRoot", cancellationToken);
            _workspaceGrid = await context.UiManager.FindElementAsync<Grid>(Info.PluginIdentifier, "ReceiverWorkspaceGrid", cancellationToken);
            _receiverActionsCard = await context.UiManager.FindElementAsync<FrameworkElement>(Info.PluginIdentifier, "ReceiverActionsCard", cancellationToken);
            StackPanel? optionsHost = await context.UiManager.FindElementAsync<StackPanel>(Info.PluginIdentifier, "NowPlayingOptionsHost", cancellationToken);
            Border? channelControlCard = await context.UiManager.FindElementAsync<Border>(Info.PluginIdentifier, "ChannelControlCard", cancellationToken);
            _eventNameTextBlock = await context.UiManager.FindElementAsync<TextBlock>(Info.PluginIdentifier, "NowPlayingEventName", cancellationToken);
            _eventTimeTextBlock = await context.UiManager.FindElementAsync<TextBlock>(Info.PluginIdentifier, "NowPlayingEventTime", cancellationToken);
            _eventProgressBar = await context.UiManager.FindElementAsync<ProgressBar>(Info.PluginIdentifier, "NowPlayingProgressBar", cancellationToken);

            if (_workspaceGrid is not null && _receiverActionsCard is not null)
            {
                _scheduleView = new RtnScheduleView(LoadScheduleAsync, SetReceiverChannelAsync, OpenFilterSettingsAsync);
                _scheduleCard = new Border
                {
                    Child = _scheduleView,
                    Margin = new Thickness(0, 0, 0, 18),
                    Style = System.Windows.Application.Current.TryFindResource("CardBorderStyle") as Style
                };
                _scheduleRow = new RowDefinition { Height = GridLength.Auto };
                _workspaceGrid.RowDefinitions.Insert(3, _scheduleRow);
                Grid.SetRow(_receiverActionsCard, 4);
                Grid.SetRow(_scheduleCard, 3);
                _workspaceGrid.Children.Add(_scheduleCard);
            }

            if (optionsHost is not null)
            {
                _overrideCheckBox = new CheckBox
                {
                    Content = "Use RTN schedule for now playing",
                    IsChecked = _settings.UseRtnScheduleForNowPlaying,
                    Margin = new Thickness(0, 2, 0, 0),
                    Style = System.Windows.Application.Current.TryFindResource("ModernCheckBoxStyle") as Style
                };
                _overrideCheckBox.Checked += OverrideCheckBoxChanged;
                _overrideCheckBox.Unchecked += OverrideCheckBoxChanged;
                optionsHost.Children.Add(_overrideCheckBox);
            }

            if (channelControlCard?.Child is Panel channelControlHost)
            {
                _channelControlHost = channelControlHost;
                StackPanel luckyButtonContent = new() { HorizontalAlignment = HorizontalAlignment.Center, Orientation = Orientation.Horizontal };
                luckyButtonContent.Children.Add(new PackIconMaterial { Width = 17, Height = 17, Margin = new Thickness(0, 0, 8, 0), Kind = PackIconMaterialKind.DiceMultiple });
                luckyButtonContent.Children.Add(new TextBlock { Text = "Feeling Lucky" });
                _feelingLuckyButton = new Button
                {
                    Content = luckyButtonContent,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 10, 0, 0),
                    Style = System.Windows.Application.Current.TryFindResource("SuccessButtonStyle") as Style,
                    ToolTip = "Left-click to choose a channel. Right-click to choose a receiver scope and run."
                };
                _feelingLuckyButton.Click += FeelingLuckyButtonClick;
                _feelingLuckyButton.PreviewMouseRightButtonUp += FeelingLuckyButtonPreviewMouseRightButtonUp;
                _channelControlHost.Children.Add(_feelingLuckyButton);
                UpdateFeelingLuckyState();
            }

            if (_eventNameTextBlock is not null)
                _eventNameBinding = BindingOperations.GetBindingBase(_eventNameTextBlock, TextBlock.TextProperty);

            if (_eventTimeTextBlock is not null)
                _eventTimeBinding = BindingOperations.GetBindingBase(_eventTimeTextBlock, TextBlock.TextProperty);

            if (_eventProgressBar is not null)
                _eventProgressBinding = BindingOperations.GetBindingBase(_eventProgressBar, ProgressBar.ValueProperty);

            context.UiManager.RegisterCleanup(Info.PluginIdentifier, CleanupUi);
        }

        private void CleanupUi()
        {
            RestoreReceiverEpgBindings();

            if (_workspaceGrid is not null && _scheduleCard is not null)
            {
                _workspaceGrid.Children.Remove(_scheduleCard);

                if (_receiverActionsCard is not null)
                    Grid.SetRow(_receiverActionsCard, 3);

                if (_scheduleRow is not null)
                    _workspaceGrid.RowDefinitions.Remove(_scheduleRow);
            }

            if (_overrideCheckBox is not null)
            {
                _overrideCheckBox.Checked -= OverrideCheckBoxChanged;
                _overrideCheckBox.Unchecked -= OverrideCheckBoxChanged;
                (VisualTreeHelper.GetParent(_overrideCheckBox) as Panel)?.Children.Remove(_overrideCheckBox);
            }

            if (_feelingLuckyButton is not null)
            {
                _feelingLuckyButton.Click -= FeelingLuckyButtonClick;
                _feelingLuckyButton.PreviewMouseRightButtonUp -= FeelingLuckyButtonPreviewMouseRightButtonUp;
                _channelControlHost?.Children.Remove(_feelingLuckyButton);
            }

            CloseFeelingLuckyModal();
            CloseFilterSettingsModal();

            _scheduleCard = null;
            _mainViewRoot = null;
            _workspaceGrid = null;
            _receiverActionsCard = null;
            _scheduleRow = null;
            _overrideCheckBox = null;
            _eventNameTextBlock = null;
            _eventTimeTextBlock = null;
            _eventNameBinding = null;
            _eventTimeBinding = null;
            _eventProgressBar = null;
            _eventProgressBinding = null;
            _feelingLuckyButton = null;
            _feelingLuckyReceiverIds.Clear();
            _hasCustomFeelingLuckyScope = false;
            _channelControlHost = null;
            _scheduleView = null;
        }

        private async Task OpenFilterSettingsAsync()
        {
            if (_settingsModalOverlay is not null)
                return;

            if (_mainViewRoot is null)
            {
                await ShowNotificationAsync("RTN settings unavailable", "The RTN settings modal could not be opened.", PluginNotificationSeverity.Error, CancellationToken.None);
                return;
            }

            string[] eventTitles = _schedule.Select(entry => entry.EventName).Where(title => !string.IsNullOrWhiteSpace(title)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(title => title).ToArray();
            RtnFilterSettingsView settingsView = new(eventTitles, _settings.EventFilterMode, _settings.FilteredEventTitles);
            Grid modalOverlay = CreateFilterSettingsModalOverlay(settingsView);
            _filterSettingsView = settingsView;
            _settingsModalOverlay = modalOverlay;
            _mainViewRoot.Children.Add(modalOverlay);
            bool wasSaved = await settingsView.Completion;

            if (!wasSaved)
            {
                CloseFilterSettingsModal();
                return;
            }

            _settings.EventFilterMode = settingsView.SelectedFilterMode;
            _settings.FilteredEventTitles = settingsView.SelectedTitles.ToList();

            try
            {
                await GetContext().DataStore.WriteAsync("setting-EventFilterMode", JsonSerializer.SerializeToElement(_settings.EventFilterMode));
                await GetContext().DataStore.WriteAsync("setting-FilteredEventTitles", JsonSerializer.SerializeToElement(_settings.FilteredEventTitles));
                _scheduleView?.SetEntries(GetFilteredSchedule());
                UpdateNowPlayingDisplay();
                CloseFilterSettingsModal();
                await ShowNotificationAsync("RTN settings saved", "The RTN schedule filter settings were updated.", PluginNotificationSeverity.Success, CancellationToken.None);
            }
            catch (Exception ex)
            {
                CloseFilterSettingsModal();
                await ShowNotificationAsync("RTN settings could not be saved", ex.Message, PluginNotificationSeverity.Error, CancellationToken.None);
            }
        }

        private Grid CreateFilterSettingsModalOverlay(RtnFilterSettingsView settingsView)
        {
            Grid overlay = new()
            {
                Background = new SolidColorBrush(Color.FromArgb(178, 5, 7, 12)),
                Focusable = true
            };
            Grid.SetRow(overlay, 0);
            Grid.SetRowSpan(overlay, Math.Max(1, _mainViewRoot?.RowDefinitions.Count ?? 1));
            Panel.SetZIndex(overlay, 10000);
            Border modalCard = new()
            {
                Width = 620,
                MaxHeight = 720,
                Margin = new Thickness(28),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(24),
                Child = settingsView,
                Style = System.Windows.Application.Current.TryFindResource("CardBorderStyle") as Style
            };
            overlay.Children.Add(modalCard);
            return overlay;
        }

        private void CloseFilterSettingsModal()
        {
            _filterSettingsView?.Cancel();

            if (_settingsModalOverlay is not null)
                _mainViewRoot?.Children.Remove(_settingsModalOverlay);

            _filterSettingsView = null;
            _settingsModalOverlay = null;
        }

        private async Task<IReadOnlyList<RtnScheduleEntry>> LoadScheduleAsync(bool forceRefresh, CancellationToken cancellationToken)
        {
            try
            {
                _schedule = await GetScheduleService().GetTodayAsync(forceRefresh, cancellationToken);
                UpdateNowPlayingDisplay();
                IReadOnlyList<RtnScheduleEntry> filteredSchedule = GetFilteredSchedule();
                _scheduleView?.SetEntries(filteredSchedule);
                return filteredSchedule;
            }
            catch (Exception ex)
            {
                await ShowNotificationAsync("RTN schedule unavailable", ex.Message, PluginNotificationSeverity.Error, cancellationToken);
                return GetFilteredSchedule();
            }
        }

        private async Task SetReceiverChannelAsync(RtnScheduleEntry entry)
        {
            IPluginContext context = GetContext();
            Receiver? receiver = context.ReceiverManager.SelectedReceiver;

            if (receiver is null)
            {
                await ShowNotificationAsync("No receiver selected", "Select a receiver before choosing an RTN event.", PluginNotificationSeverity.Information, CancellationToken.None);
                return;
            }

            if (receiver.ConnectionStatus != ReceiverConnectionStatus.Online)
            {
                await ShowNotificationAsync("Receiver unavailable", $"{receiver.Configuration.Name} is not online.", PluginNotificationSeverity.Error, CancellationToken.None);
                return;
            }

            int serviceId = entry.Channel + 100;
            FORCE_CH_SWITCH command = new();
            command.AddPayload(new CMD_PAYLOAD(serviceId: (ushort)serviceId));
            var result = await context.ReceiverCommandManager.SendCommandAsync<JsonElement>(receiver.Id, command);

            if (!result.IsSuccess)
            {
                await ShowNotificationAsync("Channel change failed", result.ErrorMessage ?? "The receiver rejected the channel change.", PluginNotificationSeverity.Error, CancellationToken.None);
                return;
            }

            await ShowNotificationAsync("Channel updated", $"{receiver.Configuration.Name} was sent to RTN channel {entry.Channel}: {entry.EventName}.", PluginNotificationSeverity.Success, CancellationToken.None);
            await Task.Delay(TimeSpan.FromSeconds(2));
            await context.ReceiverCommandManager.RefreshReceiverEpgAsync(receiver.Id);
        }

        private async void OverrideCheckBoxChanged(object sender, RoutedEventArgs e)
        {
            _settings.UseRtnScheduleForNowPlaying = _overrideCheckBox?.IsChecked == true;
            UpdateNowPlayingDisplay();

            try
            {
                await GetContext().DataStore.WriteAsync("setting-UseRtnScheduleForNowPlaying", JsonSerializer.SerializeToElement(_settings.UseRtnScheduleForNowPlaying));
            }
            catch (Exception ex)
            {
                await ShowNotificationAsync("RTN settings could not be saved", ex.Message, PluginNotificationSeverity.Error, CancellationToken.None);
            }
        }

        public IReadOnlyList<PluginSettingOption> GetSettingOptions(string settingKey)
        {
            if (settingKey == nameof(RtnPluginSettings.EventFilterMode))
                return new[] { new PluginSettingOption("Off", "Off"), new PluginSettingOption("Blacklist", "Blacklist"), new PluginSettingOption("Whitelist", "Whitelist") };

            if (settingKey == nameof(RtnPluginSettings.FilteredEventTitles))
                return _schedule.Select(entry => entry.EventName).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name).Select(name => new PluginSettingOption(name, name)).ToArray();

            return Array.Empty<PluginSettingOption>();
        }

        public Task OnSettingChangedAsync(string settingKey, CancellationToken cancellationToken = default)
        {
            if (settingKey == nameof(RtnPluginSettings.UseRtnScheduleForNowPlaying) && _overrideCheckBox is not null)
                _overrideCheckBox.IsChecked = _settings.UseRtnScheduleForNowPlaying;

            _scheduleView?.SetEntries(GetFilteredSchedule());
            UpdateNowPlayingDisplay();
            return Task.CompletedTask;
        }

        private IReadOnlyList<RtnScheduleEntry> GetFilteredSchedule()
        {
            HashSet<string> titles = _settings.FilteredEventTitles.ToHashSet(StringComparer.OrdinalIgnoreCase);

            return _settings.EventFilterMode switch
            {
                "Blacklist" => _schedule.Where(entry => !titles.Contains(entry.EventName)).ToArray(),
                "Whitelist" => _schedule.Where(entry => titles.Contains(entry.EventName)).ToArray(),
                _ => _schedule
            };
        }

        private async void FeelingLuckyButtonClick(object sender, RoutedEventArgs e)
        {
            await RunFeelingLuckyAsync(GetFeelingLuckyReceivers());
        }

        private async Task RunFeelingLuckyAsync(IReadOnlyList<Receiver> scopedReceivers)
        {
            IPluginContext context = GetContext();
            Receiver? selectedReceiver = context.ReceiverManager.SelectedReceiver;

            if (selectedReceiver is null || selectedReceiver.ConnectionStatus != ReceiverConnectionStatus.Online)
            {
                await ShowNotificationAsync("Receiver unavailable", "Select an online receiver before using Feeling Lucky.", PluginNotificationSeverity.Error, CancellationToken.None);
                return;
            }

            if (scopedReceivers.Count == 0)
            {
                await ShowNotificationAsync("Feeling Lucky scope is empty", "Right-click Feeling Lucky and select at least one receiver.", PluginNotificationSeverity.Information, CancellationToken.None);
                return;
            }

            HashSet<int> occupiedChannels = scopedReceivers.Select(receiver => receiver.ChannelInformation?.ServiceId ?? 0).Select(serviceId => serviceId is >= 101 and <= 150 ? serviceId - 100 : serviceId).Where(channel => channel is >= 1 and <= 50).ToHashSet();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            RtnScheduleEntry[] candidates = GetFilteredSchedule().Where(entry => now >= entry.StartTime.ToUniversalTime() && now < entry.EndTime.ToUniversalTime() && !occupiedChannels.Contains(entry.Channel)).GroupBy(entry => entry.Channel).Select(group => group.MinBy(entry => Math.Abs((entry.StartTime.ToUniversalTime() - now).Ticks))!).ToArray();

            if (candidates.Length == 0)
            {
                await ShowNotificationAsync("Feeling Lucky failed", "Failed to find an event to play.", PluginNotificationSeverity.Error, CancellationToken.None);
                return;
            }

            await SetReceiverChannelAsync(candidates[Random.Shared.Next(candidates.Length)]);
        }

        private async void FeelingLuckyButtonPreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;

            if (_feelingLuckyModalOverlay is not null)
                return;

            if (_mainViewRoot is null)
            {
                await ShowNotificationAsync("Feeling Lucky unavailable", "The receiver scope popup could not be opened.", PluginNotificationSeverity.Error, CancellationToken.None);
                return;
            }

            IReadOnlyList<Receiver> receivers = GetContext().ReceiverManager.Receivers;
            HashSet<Guid> availableReceiverIds = receivers.Where(receiver => receiver.ConnectionStatus == ReceiverConnectionStatus.Online).Select(receiver => receiver.Id).ToHashSet();

            if (_hasCustomFeelingLuckyScope)
                _feelingLuckyReceiverIds.RemoveWhere(receiverId => !availableReceiverIds.Contains(receiverId));
            else
            {
                _feelingLuckyReceiverIds.Clear();

                foreach (Receiver receiver in receivers.Where(receiver => receiver.ConnectionStatus == ReceiverConnectionStatus.Online))
                    _feelingLuckyReceiverIds.Add(receiver.Id);
            }

            FeelingLuckyReceiverScopeView scopeView = new(receivers, _feelingLuckyReceiverIds);
            Grid modalOverlay = CreateFeelingLuckyModalOverlay(scopeView);
            _feelingLuckyScopeView = scopeView;
            _feelingLuckyModalOverlay = modalOverlay;
            _mainViewRoot.Children.Add(modalOverlay);
            bool wasSubmitted = await scopeView.Completion;

            if (!wasSubmitted)
            {
                CloseFeelingLuckyModal();
                return;
            }

            _hasCustomFeelingLuckyScope = true;
            _feelingLuckyReceiverIds.Clear();
            _feelingLuckyReceiverIds.UnionWith(scopeView.SelectedReceiverIds);
            IReadOnlyList<Receiver> scopedReceivers = receivers.Where(receiver => _feelingLuckyReceiverIds.Contains(receiver.Id)).ToArray();
            CloseFeelingLuckyModal();
            await RunFeelingLuckyAsync(scopedReceivers);
        }

        private Grid CreateFeelingLuckyModalOverlay(FeelingLuckyReceiverScopeView scopeView)
        {
            Grid overlay = new()
            {
                Background = new SolidColorBrush(Color.FromArgb(178, 5, 7, 12)),
                Focusable = true
            };
            Grid.SetRow(overlay, 0);
            Grid.SetRowSpan(overlay, Math.Max(1, _mainViewRoot?.RowDefinitions.Count ?? 1));
            Panel.SetZIndex(overlay, 10000);
            Border modalCard = new()
            {
                Width = 520,
                MaxHeight = 650,
                Margin = new Thickness(28),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = System.Windows.Application.Current.TryFindResource("WindowBackgroundBrush") as Brush,
                BorderBrush = System.Windows.Application.Current.TryFindResource("BorderBrush") as Brush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Child = scopeView,
                Effect = new DropShadowEffect { BlurRadius = 32, Opacity = 0.45, ShadowDepth = 8, Color = Colors.Black }
            };
            overlay.Children.Add(modalCard);
            return overlay;
        }

        private void CloseFeelingLuckyModal()
        {
            _feelingLuckyScopeView?.Cancel();

            if (_feelingLuckyModalOverlay is not null)
                _mainViewRoot?.Children.Remove(_feelingLuckyModalOverlay);

            _feelingLuckyScopeView = null;
            _feelingLuckyModalOverlay = null;
        }

        private IReadOnlyList<Receiver> GetFeelingLuckyReceivers()
        {
            IReadOnlyList<Receiver> receivers = GetContext().ReceiverManager.Receivers.Where(receiver => receiver.ConnectionStatus == ReceiverConnectionStatus.Online).ToArray();

            if (!_hasCustomFeelingLuckyScope)
                return receivers;

            return receivers.Where(receiver => _feelingLuckyReceiverIds.Contains(receiver.Id)).ToArray();
        }

        private void SelectedReceiverChanged(object? sender, ReceiverSelectionChangedEventArgs e)
        {
            UpdateFeelingLuckyState();
            UpdateNowPlayingDisplay();
        }

        private void UpdateFeelingLuckyState()
        {
            if (_feelingLuckyButton is not null)
                _feelingLuckyButton.IsEnabled = GetContext().ReceiverManager.SelectedReceiver is not null;
        }

        private void ReceiverChanged(object? sender, ReceiverChangedEventArgs e)
        {
            if (GetContext().ReceiverManager.SelectedReceiver?.Id == e.Receiver.Id)
                UpdateNowPlayingDisplay();
        }

        private void DisplayTimerTick(object? sender, EventArgs e)
        {
            UpdateNowPlayingDisplay();
        }

        private void UpdateNowPlayingDisplay()
        {
            if (_overrideCheckBox?.IsChecked != true)
            {
                RestoreReceiverEpgBindings();
                return;
            }

            Receiver? receiver = GetContext().ReceiverManager.SelectedReceiver;
            int serviceId = receiver?.ChannelInformation?.ServiceId ?? 0;
            int channel = serviceId is >= 101 and <= 150 ? serviceId - 100 : serviceId;
            DateTimeOffset now = DateTimeOffset.UtcNow;
            RtnScheduleEntry? currentEntry = _schedule.FirstOrDefault(entry => entry.Channel == channel && entry.StartTime.ToUniversalTime() <= now && entry.EndTime.ToUniversalTime() > now);

            if (_eventNameTextBlock is not null)
                _eventNameTextBlock.Text = currentEntry?.EventName ?? "No RTN event scheduled";

            if (_eventTimeTextBlock is not null)
                _eventTimeTextBlock.Text = currentEntry is null ? "—" : $"{currentEntry.StartTimeText} – {currentEntry.EndTimeText}";

            if (_eventProgressBar is not null)
                _eventProgressBar.Value = currentEntry is null ? 0 : CalculateProgress(currentEntry.StartTime, currentEntry.EndTime, now);
        }

        private void RestoreReceiverEpgBindings()
        {
            if (_eventNameTextBlock is not null && _eventNameBinding is not null)
                BindingOperations.SetBinding(_eventNameTextBlock, TextBlock.TextProperty, _eventNameBinding);

            if (_eventTimeTextBlock is not null && _eventTimeBinding is not null)
                BindingOperations.SetBinding(_eventTimeTextBlock, TextBlock.TextProperty, _eventTimeBinding);

            if (_eventProgressBar is not null && _eventProgressBinding is not null)
                BindingOperations.SetBinding(_eventProgressBar, ProgressBar.ValueProperty, _eventProgressBinding);
        }

        private static double CalculateProgress(DateTimeOffset startTime, DateTimeOffset endTime, DateTimeOffset now)
        {
            TimeSpan duration = endTime - startTime;

            if (duration <= TimeSpan.Zero)
                return 0;

            double progress = (now - startTime.ToUniversalTime()).TotalMilliseconds / duration.TotalMilliseconds * 100;
            return Math.Clamp(progress, 0, 100);
        }

        private Task ShowNotificationAsync(string title, string message, PluginNotificationSeverity severity, CancellationToken cancellationToken)
        {
            return GetContext().UiManager.ShowNotificationAsync(Info.PluginIdentifier, new PluginNotificationRequest(title, message, severity), cancellationToken);
        }

        private IPluginContext GetContext()
        {
            return _context ?? throw new InvalidOperationException("The RTN plugin has not been initialized.");
        }

        private RtnScheduleService GetScheduleService()
        {
            return _scheduleService ?? throw new InvalidOperationException("The RTN schedule service is not enabled.");
        }
    }

}
