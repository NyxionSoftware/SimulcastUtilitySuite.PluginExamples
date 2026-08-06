using ExamplePlugin.Commands;
using ExamplePlugin.Models;
using ExamplePlugin.Settings;
using Microsoft.Extensions.Logging;
using SimulcastUtility.Core.Enums;
using SimulcastUtility.Core.Models;
using SimulcastUtility.Plugins.Interfaces;
using SimulcastUtility.Plugins.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace ExamplePlugin.ViewModels
{
    public sealed class ShowcaseViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly IPluginContext _context;
        private readonly Guid _pluginIdentifier;
        private readonly ExamplePluginSettings _settings;
        private readonly CancellationToken _lifetimeCancellationToken;
        private readonly Dictionary<Guid, DateTimeOffset> _receiverRefreshCooldowns = new();
        private readonly HashSet<Guid> _refreshingReceivers = new();
        private readonly object _receiverRefreshLock = new();
        private static readonly TimeSpan ReceiverRefreshCooldown = TimeSpan.FromSeconds(5);
        private CancellationTokenSource? _taskCancellation;
        private string _selectedReceiverText = "No receiver selected";
        private string _activityText = "Ready";
        private double _taskProgress;
        private bool _isTaskRunning;
        private bool _isModalVisible;
        private string _modalTitle = string.Empty;
        private string _modalMessage = string.Empty;
        private bool _disposed;
        private bool _isLightTitleBar;
        private bool _isCustomLogoEnabled;

        public event PropertyChangedEventHandler? PropertyChanged;

        public event EventHandler? BackRequested;

        public ObservableCollection<ReceiverSummary> Receivers { get; } = new();

        public ExamplePluginSettings PluginSettings => _settings;

        public string Greeting => $"Welcome, {_settings.DisplayName}";

        public string SelectedReceiverText
        {
            get => _selectedReceiverText;
            private set => SetProperty(ref _selectedReceiverText, value);
        }

        public string ActivityText
        {
            get => _activityText;
            private set => SetProperty(ref _activityText, value);
        }

        public double TaskProgress
        {
            get => _taskProgress;
            private set => SetProperty(ref _taskProgress, value);
        }

        public bool IsTaskRunning
        {
            get => _isTaskRunning;
            private set
            {
                if (!SetProperty(ref _isTaskRunning, value))
                    return;

                RunTaskCommand.NotifyCanExecuteChanged();
                CancelTaskCommand.NotifyCanExecuteChanged();
            }
        }

        public bool IsModalVisible
        {
            get => _isModalVisible;
            private set
            {
                if (!SetProperty(ref _isModalVisible, value))
                    return;

                OnPropertyChanged(nameof(ModalVisibility));
            }
        }

        public Visibility ModalVisibility => IsModalVisible ? Visibility.Visible : Visibility.Collapsed;

        public Visibility NotificationCardVisibility => IsAnyDemonstrationEnabled("Notifications", "Modal");

        public Visibility NotificationsVisibility => IsDemonstrationEnabled("Notifications");

        public Visibility ModalDemonstrationVisibility => IsDemonstrationEnabled("Modal");

        public Visibility ThemeCardVisibility => IsAnyDemonstrationEnabled("Themes", "Main Window");

        public Visibility ThemesVisibility => IsDemonstrationEnabled("Themes");

        public Visibility MainWindowVisibility => IsDemonstrationEnabled("Main Window");

        public Visibility ReceiverQueryVisibility => IsDemonstrationEnabled("Receiver Query");

        public Visibility AsyncTaskVisibility => IsDemonstrationEnabled("Async Task");

        public Visibility DataStoreVisibility => IsDemonstrationEnabled("Data Store");

        public string ModalTitle
        {
            get => _modalTitle;
            private set => SetProperty(ref _modalTitle, value);
        }

        public string ModalMessage
        {
            get => _modalMessage;
            private set => SetProperty(ref _modalMessage, value);
        }

        public ICommand BackCommand { get; }

        public ICommand InformationNotificationCommand { get; }

        public ICommand SuccessNotificationCommand { get; }

        public ICommand ErrorNotificationCommand { get; }

        public AsyncRelayCommand QueryReceiversCommand { get; }

        public AsyncRelayCommand<ReceiverSummary> RefreshReceiverCommand { get; }

        public AsyncRelayCommand RunTaskCommand { get; }

        public RelayCommand CancelTaskCommand { get; }

        public AsyncRelayCommand SaveDataCommand { get; }

        public AsyncRelayCommand ReadDataCommand { get; }

        public AsyncRelayCommand ApplyAccentCommand { get; }

        public AsyncRelayCommand ApplyThemeCommand { get; }

        public AsyncRelayCommand ResetThemeCommand { get; }

        public ICommand ShowModalCommand { get; }

        public ICommand CloseModalCommand { get; }

        public AsyncRelayCommand ShowHostConfirmationCommand { get; }

        public AsyncRelayCommand ManageReceiversCommand { get; }

        public AsyncRelayCommand DemonstrateMainWindowCommand { get; }

        public AsyncRelayCommand ToggleWindowChromeCommand { get; }

        public AsyncRelayCommand ToggleCustomLogoCommand { get; }

        public bool IsLightTitleBar
        {
            get => _isLightTitleBar;
            private set => SetProperty(ref _isLightTitleBar, value);
        }

        public bool IsCustomLogoEnabled
        {
            get => _isCustomLogoEnabled;
            private set => SetProperty(ref _isCustomLogoEnabled, value);
        }

        public ShowcaseViewModel(IPluginContext context, Guid pluginIdentifier, ExamplePluginSettings settings, CancellationToken lifetimeCancellationToken)
        {
            _context = context;
            _pluginIdentifier = pluginIdentifier;
            _settings = settings;
            _lifetimeCancellationToken = lifetimeCancellationToken;
            BackCommand = new RelayCommand(() => BackRequested?.Invoke(this, EventArgs.Empty));
            InformationNotificationCommand = new RelayCommand(() => _ = ShowNotificationAsync("Information example", "The plugin posted an informational notification.", PluginNotificationSeverity.Information));
            SuccessNotificationCommand = new RelayCommand(() => _ = ShowNotificationAsync("Success example", "The plugin operation completed successfully.", PluginNotificationSeverity.Success));
            ErrorNotificationCommand = new RelayCommand(() => _ = ShowNotificationAsync("Error example", "This is a demonstration error. Nothing actually failed.", PluginNotificationSeverity.Error));
            QueryReceiversCommand = CreateAsyncCommand(QueryReceiversAsync);
            RefreshReceiverCommand = new AsyncRelayCommand<ReceiverSummary>(RefreshReceiverAsync, HandleAsyncCommandError, _lifetimeCancellationToken);
            RunTaskCommand = CreateAsyncCommand(RunTaskAsync, () => !IsTaskRunning);
            CancelTaskCommand = new RelayCommand(CancelTask, () => IsTaskRunning);
            SaveDataCommand = CreateAsyncCommand(SaveDataAsync);
            ReadDataCommand = CreateAsyncCommand(ReadDataAsync);
            ApplyAccentCommand = CreateAsyncCommand(ApplyAccentAsync);
            ApplyThemeCommand = CreateAsyncCommand(ApplyThemeAsync);
            ResetThemeCommand = CreateAsyncCommand(ResetThemeAsync);
            ShowModalCommand = new RelayCommand(() => ShowModal("In-page modal", "Plugins can create themed overlays within their own pages without opening another window."));
            CloseModalCommand = new RelayCommand(() => IsModalVisible = false);
            ShowHostConfirmationCommand = CreateAsyncCommand(ShowHostConfirmationAsync);
            ManageReceiversCommand = CreateAsyncCommand(token => _context.ApplicationDispatcher.DispatchAsync(new PluginApplicationCommand("manage-receivers", new Dictionary<string, string?>()), token));
            DemonstrateMainWindowCommand = CreateAsyncCommand(DemonstrateMainWindowAsync);
            ToggleWindowChromeCommand = CreateAsyncCommand(ToggleWindowChromeAsync);
            ToggleCustomLogoCommand = CreateAsyncCommand(ToggleCustomLogoAsync);
            _context.ReceiverManager.SelectedReceiverChanged += SelectedReceiverChanged;
            UpdateSelectedReceiver();
        }

        public void RefreshSettings()
        {
            OnPropertyChanged(nameof(Greeting));
            OnPropertyChanged(nameof(NotificationCardVisibility));
            OnPropertyChanged(nameof(NotificationsVisibility));
            OnPropertyChanged(nameof(ModalDemonstrationVisibility));
            OnPropertyChanged(nameof(ThemeCardVisibility));
            OnPropertyChanged(nameof(ThemesVisibility));
            OnPropertyChanged(nameof(MainWindowVisibility));
            OnPropertyChanged(nameof(ReceiverQueryVisibility));
            OnPropertyChanged(nameof(AsyncTaskVisibility));
            OnPropertyChanged(nameof(DataStoreVisibility));
        }

        public async Task SaveSettingsAsync(CancellationToken cancellationToken = default)
        {
            // These names intentionally match PluginManager's setting-* convention so both settings surfaces
            // read and write the same persisted values.
            await _context.DataStore.WriteAsync("setting-DisplayName", JsonSerializer.SerializeToElement(_settings.DisplayName), cancellationToken);
            await _context.DataStore.WriteAsync("setting-SampleNumber", JsonSerializer.SerializeToElement(_settings.SampleNumber), cancellationToken);
            await _context.DataStore.WriteAsync("setting-EnableGreeting", JsonSerializer.SerializeToElement(_settings.EnableGreeting), cancellationToken);
            await _context.DataStore.WriteAsync("setting-ConfirmReceiverRefresh", JsonSerializer.SerializeToElement(_settings.ConfirmReceiverRefresh), cancellationToken);
            await _context.DataStore.WriteAsync("setting-PreferredAccent", JsonSerializer.SerializeToElement(_settings.PreferredAccent), cancellationToken);
            await _context.DataStore.WriteAsync("setting-EnabledDemonstrations", JsonSerializer.SerializeToElement(_settings.EnabledDemonstrations), cancellationToken);
            RefreshSettings();
            _context.Logger.LogInformation("Saved Plugin API Showcase settings from the plugin-owned modal");
            await ShowNotificationAsync("Plugin settings saved", "The Plugin API Showcase settings were updated.", PluginNotificationSeverity.Success);
        }

        private Visibility IsDemonstrationEnabled(string demonstration)
        {
            return _settings.EnabledDemonstrations.Contains(demonstration, StringComparer.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility IsAnyDemonstrationEnabled(params string[] demonstrations)
        {
            return demonstrations.Any(demonstration => _settings.EnabledDemonstrations.Contains(demonstration, StringComparer.OrdinalIgnoreCase)) ? Visibility.Visible : Visibility.Collapsed;
        }

        private AsyncRelayCommand CreateAsyncCommand(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null)
        {
            return new AsyncRelayCommand(execute, canExecute, HandleAsyncCommandError, _lifetimeCancellationToken);
        }

        private void HandleAsyncCommandError(Exception exception)
        {
            _context.Logger.LogError(exception, "A Plugin API Showcase command failed");
            _ = _context.UiManager.ShowNotificationAsync(_pluginIdentifier, new PluginNotificationRequest("Plugin command failed", exception.Message, PluginNotificationSeverity.Error));
        }

        private async Task ShowNotificationAsync(string title, string message, PluginNotificationSeverity severity)
        {
            _context.Logger.LogInformation("Posting {Severity} showcase notification: {Title}", severity, title);
            await _context.UiManager.ShowNotificationAsync(_pluginIdentifier, new PluginNotificationRequest(title, message, severity), _lifetimeCancellationToken);
        }

        private async Task QueryReceiversAsync(CancellationToken cancellationToken)
        {
            ActivityText = "Reading receiver information...";
            IReadOnlyList<Receiver> persistedReceivers = await _context.ReceiverRepository.LoadAsync(cancellationToken);
            Dictionary<Guid, Receiver> liveReceivers = _context.ReceiverManager.Receivers.ToDictionary(receiver => receiver.Id);
            Receivers.Clear();

            foreach (Receiver persistedReceiver in persistedReceivers)
            {
                Receiver receiver = liveReceivers.GetValueOrDefault(persistedReceiver.Id) ?? persistedReceiver;
                // ReceiverRepository provides persisted configuration; ReceiverManager supplies current runtime state.
                Receivers.Add(new ReceiverSummary(receiver.Id, receiver.Configuration.Name, receiver.Configuration.IpAddress, receiver.ConnectionStatus.ToString(), receiver.ActivityStatus.ToString(), receiver.ChannelInformation?.ChannelName ?? "—"));
            }

            ActivityText = $"Safely read {Receivers.Count} receiver{(Receivers.Count == 1 ? string.Empty : "s")}.";
            _context.Logger.LogInformation("Queried {ReceiverCount} receivers without modifying them", Receivers.Count);
        }

        private async Task RefreshReceiverAsync(ReceiverSummary? receiverSummary, CancellationToken cancellationToken)
        {
            if (receiverSummary is null)
                return;

            Receiver? receiver = _context.ReceiverManager.GetReceiver(receiverSummary.Id);

            if (receiver is null)
            {
                await ShowNotificationAsync("Receiver unavailable", "The selected receiver is no longer configured.", PluginNotificationSeverity.Error);
                return;
            }

            // Never send network work blindly. Validate selection and online state first.
            if (receiver.ConnectionStatus != ReceiverConnectionStatus.Online)
            {
                await ShowNotificationAsync("Receiver unavailable", $"{receiver.Configuration.Name} must be online before it can be refreshed.", PluginNotificationSeverity.Error);
                return;
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;

            lock (_receiverRefreshLock)
            {
                DateTimeOffset hostCooldown = receiver.LastRefreshRequestedUtc?.Add(ReceiverRefreshCooldown) ?? DateTimeOffset.MinValue;
                DateTimeOffset pluginCooldown = _receiverRefreshCooldowns.GetValueOrDefault(receiver.Id);
                DateTimeOffset availableAt = hostCooldown > pluginCooldown ? hostCooldown : pluginCooldown;

                if (_refreshingReceivers.Contains(receiver.Id) || now < availableAt)
                {
                    double seconds = Math.Max(1, Math.Ceiling((availableAt - now).TotalSeconds));
                    _ = ShowNotificationAsync("Refresh cooling down", $"Wait approximately {seconds:0} second{(seconds == 1 ? string.Empty : "s")} before refreshing {receiver.Configuration.Name} again.", PluginNotificationSeverity.Information);
                    return;
                }

                // Reserve the cooldown before awaiting so rapid repeated clicks cannot race each other.
                _refreshingReceivers.Add(receiver.Id);
                _receiverRefreshCooldowns[receiver.Id] = now.Add(ReceiverRefreshCooldown);
            }

            if (_settings.ConfirmReceiverRefresh && !await _context.UiManager.ShowConfirmationAsync(_pluginIdentifier, "Refresh receiver?", $"Refresh {receiver.Configuration.Name}?", cancellationToken))
            {
                lock (_receiverRefreshLock)
                {
                    _refreshingReceivers.Remove(receiver.Id);
                    _receiverRefreshCooldowns.Remove(receiver.Id);
                }

                return;
            }

            try
            {
                ActivityText = $"Refreshing {receiver.Configuration.Name}...";
                _context.Logger.LogInformation("Refreshing receiver {ReceiverId} from the receiver context menu", receiver.Id);
                await _context.ReceiverCommandManager.RefreshReceiverAsync(receiver.Id, cancellationToken);
                ActivityText = $"Refreshed {receiver.Configuration.Name}.";
                await ShowNotificationAsync("Receiver refreshed", $"{receiver.Configuration.Name} was refreshed through IReceiverCommandManager.", PluginNotificationSeverity.Success);
            }
            finally
            {
                lock (_receiverRefreshLock)
                    _refreshingReceivers.Remove(receiver.Id);
            }
        }

        private async Task RunTaskAsync(CancellationToken cancellationToken)
        {
            // Link long-running work to plugin lifetime so DisableAsync can stop it before unload.
            _taskCancellation?.Dispose();
            _taskCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            IsTaskRunning = true;
            TaskProgress = 0;
            ActivityText = "Running cancellable asynchronous work...";
            _context.Logger.LogInformation("Showcase asynchronous task started");

            try
            {
                for (int progress = 1; progress <= 20; progress++)
                {
                    await Task.Delay(150, _taskCancellation.Token);
                    TaskProgress = progress * 5;
                }

                ActivityText = "Asynchronous work completed.";
                await ShowNotificationAsync("Async task complete", "The cancellable background operation completed.", PluginNotificationSeverity.Success);
            }
            catch (OperationCanceledException)
            {
                ActivityText = "Asynchronous work cancelled.";
                _context.Logger.LogInformation("Showcase asynchronous task was cancelled");
            }
            finally
            {
                IsTaskRunning = false;
            }
        }

        private void CancelTask()
        {
            _taskCancellation?.Cancel();
        }

        private async Task SaveDataAsync(CancellationToken cancellationToken)
        {
            int count = await _context.DataStore.ReadAsync<int?>("showcase-counter", cancellationToken) ?? 0;
            count++;
            await _context.DataStore.WriteAsync("showcase-counter", count, cancellationToken);
            ActivityText = $"Saved plugin counter value {count}.";
            _context.Logger.LogInformation("Saved showcase counter value {CounterValue}", count);
        }

        private async Task ReadDataAsync(CancellationToken cancellationToken)
        {
            int count = await _context.DataStore.ReadAsync<int?>("showcase-counter", cancellationToken) ?? 0;
            ShowModal("Plugin data store", $"The persisted showcase counter is {count}. Data is isolated to this plugin by the host.");
            _context.Logger.LogInformation("Read showcase counter value {CounterValue}", count);
        }

        private Task ApplyAccentAsync(CancellationToken cancellationToken)
        {
            string themeName = string.Equals(_settings.PreferredAccent, "Sunset", StringComparison.OrdinalIgnoreCase) ? "SunsetAccent.xaml" : "OceanAccent.xaml";
            _context.Logger.LogInformation("Applying showcase accent resource {ThemeName}", themeName);
            return _context.ThemeManager.ApplyResourceDictionaryAsync(_pluginIdentifier, CreateThemeUri(themeName), cancellationToken);
        }

        private Task ApplyThemeAsync(CancellationToken cancellationToken)
        {
            _context.Logger.LogInformation("Applying the complete showcase theme");
            return _context.ThemeManager.ApplyResourceDictionaryAsync(_pluginIdentifier, CreateThemeUri("ShowcaseTheme.xaml"), cancellationToken);
        }

        private Task ResetThemeAsync(CancellationToken cancellationToken)
        {
            _context.Logger.LogInformation("Removing showcase theme resources");
            return _context.ThemeManager.RemoveResourceDictionaryAsync(_pluginIdentifier, cancellationToken);
        }

        private async Task ShowHostConfirmationAsync(CancellationToken cancellationToken)
        {
            bool confirmed = await _context.UiManager.ShowConfirmationAsync(_pluginIdentifier, "Host confirmation", "This confirmation was requested through IPluginUiManager. Continue?", cancellationToken);
            await ShowNotificationAsync("Confirmation result", confirmed ? "You selected Yes." : "You selected No.", PluginNotificationSeverity.Information);
        }

        private async Task DemonstrateMainWindowAsync(CancellationToken cancellationToken)
        {
            string? originalTitle = null;
            await _context.UiManager.InvokeOnMainWindowAsync(_pluginIdentifier, window =>
            {
                originalTitle = window.Title;
                window.Title = "Simulcast Utility — modified briefly by Plugin API Showcase";
            }, cancellationToken);

            try
            {
                await Task.Delay(1500, cancellationToken);
            }
            finally
            {
                // Always restore host state, including when plugin disable cancels the delay.
                await _context.UiManager.InvokeOnMainWindowAsync(_pluginIdentifier, window => window.Title = originalTitle ?? "Simulcast Utility", CancellationToken.None);
            }
        }

        private async Task ToggleWindowChromeAsync(CancellationToken cancellationToken)
        {
            PluginWindowChromeMode requestedMode = IsLightTitleBar ? PluginWindowChromeMode.Dark : PluginWindowChromeMode.Light;
            await _context.ThemeManager.SetWindowChromeModeAsync(_pluginIdentifier, requestedMode, cancellationToken);
            IsLightTitleBar = requestedMode == PluginWindowChromeMode.Light;
            _context.Logger.LogInformation("Set the application title bar to {WindowChromeMode}", requestedMode);
        }

        private async Task ToggleCustomLogoAsync(CancellationToken cancellationToken)
        {
            if (IsCustomLogoEnabled)
            {
                await _context.BrandingManager.RemoveApplicationLogoAsync(_pluginIdentifier, cancellationToken);
                IsCustomLogoEnabled = false;
                _context.Logger.LogInformation("Restored the host application logo");
                return;
            }

            // Pack URIs let the host load an image compiled into the plugin without relying on loose files.
            Uri logoUri = new("/ExamplePlugin;component/Assets/ShowcaseLogo.ico", UriKind.Relative);
            await _context.BrandingManager.SetApplicationLogoAsync(_pluginIdentifier, logoUri, cancellationToken);
            IsCustomLogoEnabled = true;
            _context.Logger.LogInformation("Applied the Plugin API Showcase application logo");
        }

        private void ShowModal(string title, string message)
        {
            ModalTitle = title;
            ModalMessage = message;
            IsModalVisible = true;
        }

        private static Uri CreateThemeUri(string fileName)
        {
            // Pack URIs allow the host to load ResourceDictionary BAML directly from this plugin assembly.
            return new Uri($"/ExamplePlugin;component/Themes/{fileName}", UriKind.Relative);
        }

        private void SelectedReceiverChanged(object? sender, SimulcastUtility.Application.Events.ReceiverSelectionChangedEventArgs e)
        {
            UpdateSelectedReceiver();
        }

        private void UpdateSelectedReceiver()
        {
            Receiver? receiver = _context.ReceiverManager.SelectedReceiver;
            SelectedReceiverText = receiver is null ? "No receiver selected" : $"{receiver.Configuration.Name} • {receiver.ConnectionStatus} • {receiver.ActivityStatus}";
        }

        private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _context.ReceiverManager.SelectedReceiverChanged -= SelectedReceiverChanged;
            _taskCancellation?.Cancel();
            _taskCancellation?.Dispose();
            _taskCancellation = null;
        }
    }
}
