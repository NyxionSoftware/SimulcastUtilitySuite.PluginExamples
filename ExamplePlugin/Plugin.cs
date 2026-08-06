using ExamplePlugin.Metadata;
using ExamplePlugin.Settings;
using ExamplePlugin.ViewModels;
using ExamplePlugin.Views;
using Microsoft.Extensions.Logging;
using SimulcastUtility.Plugins.Interfaces;
using SimulcastUtility.Plugins.Models;
using System.Windows;
using System.Windows.Controls;

namespace ExamplePlugin
{
    /// <summary>
    /// Demonstrates the complete plugin lifecycle. Every event subscription and visual inserted by this
    /// class is removed by CleanupUi so the collectible plugin load context can unload successfully.
    /// </summary>
    public sealed class Plugin : ISimulcastPlugin, IPluginSettingsProvider
    {
        private IPluginContext? _context;
        private CancellationTokenSource? _lifetimeCancellation;
        private StackPanel? _toolbarHost;
        private Button? _showcaseButton;
        private ShowcaseViewModel? _viewModel;
        private ShowcaseView? _view;
        private bool _enabled;

        public IPluginInfo Info { get; } = new ExamplePlugin.Metadata.PluginInfo();

        public ExamplePluginSettings PluginSettings { get; } = new();

        object IPluginSettingsProvider.Settings => PluginSettings;

        public Task InitializeAsync(IPluginContext pluginContext, CancellationToken cancellationToken = default)
        {
            // Store only the host-provided context. Do not resolve or cache host implementation types.
            _context = pluginContext;
            pluginContext.Logger.LogInformation("Plugin API Showcase initialized from {InstallationDirectory}", pluginContext.InstallationDirectory);
            return Task.CompletedTask;
        }

        public async Task EnableAsync(CancellationToken cancellationToken = default)
        {
            if (_enabled)
                return;

            IPluginContext context = GetContext();
            _lifetimeCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _viewModel = new ShowcaseViewModel(context, Info.PluginIdentifier, PluginSettings, _lifetimeCancellation.Token);
            _viewModel.BackRequested += ViewModelBackRequested;
            _view = new ShowcaseView(_viewModel);

            // Find named extension points instead of depending on the host's concrete MainView type.
            _toolbarHost = await context.UiManager.FindElementAsync<StackPanel>(Info.PluginIdentifier, "ApplicationToolbarActions", cancellationToken);
            if (_toolbarHost is null)
                throw new InvalidOperationException("The required Simulcast Utility UI extension points were not found.");

            _showcaseButton = CreateShowcaseButton();
            _toolbarHost.Children.Insert(0, _showcaseButton);
            context.UiManager.RegisterCleanup(Info.PluginIdentifier, CleanupUi);
            _enabled = true;
            context.Logger.LogInformation("Plugin API Showcase enabled and registered its main-page action");

            if (PluginSettings.EnableGreeting)
                await context.UiManager.ShowNotificationAsync(Info.PluginIdentifier, new PluginNotificationRequest("Plugin API Showcase", "The example plugin is enabled and ready.", PluginNotificationSeverity.Success), cancellationToken);
        }

        public async Task DisableAsync(CancellationToken cancellationToken = default)
        {
            if (!_enabled)
                return;

            GetContext().Logger.LogInformation("Plugin API Showcase is disabling");
            _lifetimeCancellation?.Cancel();

            // Theme and branding resources are host-owned after application and must be explicitly released.
            await GetContext().ThemeManager.RemoveResourceDictionaryAsync(Info.PluginIdentifier, cancellationToken);
            await GetContext().BrandingManager.RemoveApplicationLogoAsync(Info.PluginIdentifier, cancellationToken);
            await GetContext().UiManager.InvokeOnMainWindowAsync(Info.PluginIdentifier, _ => CleanupUi(), cancellationToken);
            _enabled = false;
            GetContext().Logger.LogInformation("Plugin API Showcase disabled cleanly");
        }

        public async Task HandleApplicationArgumentsAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
        {
            if (arguments.Contains("--example-plugin", StringComparer.OrdinalIgnoreCase))
                await GetContext().UiManager.ShowNotificationAsync(Info.PluginIdentifier, new PluginNotificationRequest("Startup argument handled", "The --example-plugin argument reached the example plugin.", PluginNotificationSeverity.Information), cancellationToken);

            if (_enabled && arguments.Contains("--example-plugin-page", StringComparer.OrdinalIgnoreCase))
                await OpenShowcasePageAsync(cancellationToken);
        }

        public IReadOnlyList<PluginSettingOption> GetSettingOptions(string settingKey)
        {
            return settingKey switch
            {
                nameof(ExamplePluginSettings.PreferredAccent) => CreateOptions("Ocean", "Sunset"),
                nameof(ExamplePluginSettings.EnabledDemonstrations) => CreateOptions("Notifications", "Receiver Query", "Async Task", "Data Store", "Modal", "Themes", "Main Window"),
                _ => Array.Empty<PluginSettingOption>()
            };
        }

        public Task OnSettingChangedAsync(string settingKey, CancellationToken cancellationToken = default)
        {
            // The host has already updated PluginSettings and persisted the value before this callback.
            GetContext().Logger.LogInformation("Plugin setting {SettingKey} changed", settingKey);
            _viewModel?.RefreshSettings();
            return Task.CompletedTask;
        }

        private Button CreateShowcaseButton()
        {
            Button button = new()
            {
                Content = "Plugin Showcase",
                Margin = new Thickness(0, 0, 10, 0),
                MinHeight = 38,
                Padding = new Thickness(14, 8, 14, 8),
                ToolTip = "Open the Plugin API Showcase page"
            };
            button.SetResourceReference(FrameworkElement.StyleProperty, "SecondaryButtonStyle");
            button.Click += ShowcaseButtonClick;
            return button;
        }

        private async void ShowcaseButtonClick(object sender, RoutedEventArgs e)
        {
            try
            {
                await OpenShowcasePageAsync(_lifetimeCancellation?.Token ?? CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                // Disabling the plugin cancels pending UI work by design.
            }
            catch (Exception ex)
            {
                GetContext().Logger.LogError(ex, "The showcase page could not be opened");
                await GetContext().UiManager.ShowNotificationAsync(Info.PluginIdentifier, new PluginNotificationRequest("Example plugin error", ex.Message, PluginNotificationSeverity.Error));
            }
        }

        private Task OpenShowcasePageAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_view is null)
                throw new InvalidOperationException("The showcase page is not initialized.");

            // Host navigation tracks this page under the plugin identifier so unload can invalidate it safely.
            return GetContext().UiManager.NavigateToPageAsync(Info.PluginIdentifier, _view, cancellationToken);
        }

        private async void ViewModelBackRequested(object? sender, EventArgs e)
        {
            try
            {
                await GetContext().UiManager.NavigateBackAsync(Info.PluginIdentifier);
            }
            catch (Exception ex)
            {
                GetContext().Logger.LogError(ex, "The plugin could not navigate back to the main view");
            }
        }

        private void CleanupUi()
        {
            // Cleanup is intentionally idempotent because DisableAsync and the host cleanup registry may both call it.
            if (_showcaseButton is not null)
            {
                _showcaseButton.Click -= ShowcaseButtonClick;
                _toolbarHost?.Children.Remove(_showcaseButton);
            }

            if (_viewModel is not null)
            {
                _viewModel.BackRequested -= ViewModelBackRequested;
                _viewModel.Dispose();
            }

            _view?.CloseSettingsModal();

            _lifetimeCancellation?.Cancel();
            _lifetimeCancellation?.Dispose();
            _lifetimeCancellation = null;
            _showcaseButton = null;
            _toolbarHost = null;
            _view = null;
            _viewModel = null;
        }

        private IPluginContext GetContext()
        {
            return _context ?? throw new InvalidOperationException("Plugin API Showcase has not been initialized.");
        }

        private static IReadOnlyList<PluginSettingOption> CreateOptions(params string[] values)
        {
            return values.Select(value => new PluginSettingOption(value, value)).ToArray();
        }
    }
}
