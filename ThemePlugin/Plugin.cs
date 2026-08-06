using Microsoft.Extensions.Logging;
using SimulcastUtility.Plugins.Interfaces;
using SimulcastUtility.Plugins.Models;
using ThemePlugin.Metadata;
using ThemePlugin.Settings;
using ThemePlugin.Views;
using System.Windows;

namespace ThemePlugin
{
    /// <summary>
    /// Demonstrates application-wide dynamic resource theming. The plugin applies one complete dictionary at a
    /// time and always removes it during disable, allowing the collectible plugin assembly to unload cleanly.
    /// </summary>
    public sealed class Plugin : ISimulcastPlugin, IPluginSettingsProvider, IPluginSettingPreviewProvider
    {
        private static readonly IReadOnlyDictionary<string, ThemeDefinition> Themes = CreateThemes();
        private readonly ThemePluginSettings _settings = new();
        private IPluginContext? _context;

        public IPluginInfo Info { get; } = new ThemePluginInfo();
        public object Settings => _settings;

        public Task InitializeAsync(IPluginContext pluginContext, CancellationToken cancellationToken = default)
        {
            _context = pluginContext;
            pluginContext.Logger.LogInformation("Theme Collection initialized with {ThemeCount} choices", Themes.Count);
            return Task.CompletedTask;
        }

        public Task EnableAsync(CancellationToken cancellationToken = default) => ApplySelectedThemeAsync(cancellationToken);

        public async Task DisableAsync(CancellationToken cancellationToken = default)
        {
            if (_context is null)
                return;

            // Removing the dictionary also restores the host's original title-bar mode and prevents stale brushes.
            await _context.ThemeManager.RemoveResourceDictionaryAsync(Info.PluginIdentifier, cancellationToken);
            await _context.BrandingManager.RemoveApplicationLogoAsync(Info.PluginIdentifier, cancellationToken);
            _context.Logger.LogInformation("Theme Collection removed its application resources");
        }

        public Task HandleApplicationArgumentsAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public IReadOnlyList<PluginSettingOption> GetSettingOptions(string settingKey)
        {
            return settingKey == nameof(ThemePluginSettings.ApplicationTheme) ? Themes.Select(theme => new PluginSettingOption(theme.Key, theme.Value.DisplayName)).ToArray() : Array.Empty<PluginSettingOption>();
        }

        public Task OnSettingChangedAsync(string settingKey, CancellationToken cancellationToken = default)
        {
            return settingKey == nameof(ThemePluginSettings.ApplicationTheme) ? ApplySelectedThemeAsync(cancellationToken) : Task.CompletedTask;
        }

        public Task<FrameworkElement?> CreateSettingPreviewAsync(string settingKey, string selectedValue, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (settingKey != nameof(ThemePluginSettings.ApplicationTheme))
                return Task.FromResult<FrameworkElement?>(null);

            ThemeDefinition selectedTheme = Themes.GetValueOrDefault(selectedValue) ?? Themes["Default"];
            Uri? resourceUri = selectedTheme.ResourceName is null ? null : new Uri($"/ThemePlugin;component/Themes/{selectedTheme.ResourceName}.xaml", UriKind.Relative);
            FrameworkElement preview = new ThemePreviewView(selectedTheme.DisplayName, resourceUri);
            return Task.FromResult<FrameworkElement?>(preview);
        }

        private async Task ApplySelectedThemeAsync(CancellationToken cancellationToken)
        {
            IPluginContext context = _context ?? throw new InvalidOperationException("The Theme Collection has not been initialized.");
            ThemeDefinition selectedTheme = Themes.GetValueOrDefault(_settings.ApplicationTheme) ?? Themes["Default"];

            if (selectedTheme.ResourceName is null)
            {
                // Default means no plugin override. This is safer than trying to duplicate the host's default values.
                await context.ThemeManager.RemoveResourceDictionaryAsync(Info.PluginIdentifier, cancellationToken);
                await context.BrandingManager.RemoveApplicationLogoAsync(Info.PluginIdentifier, cancellationToken);
                context.Logger.LogInformation("Restored the default Simulcast Utility theme");
                return;
            }

            Uri resourceUri = new($"/ThemePlugin;component/Themes/{selectedTheme.ResourceName}.xaml", UriKind.Relative);
            await context.ThemeManager.ApplyResourceDictionaryAsync(Info.PluginIdentifier, resourceUri, cancellationToken);
            await context.ThemeManager.SetWindowChromeModeAsync(Info.PluginIdentifier, selectedTheme.ChromeMode, cancellationToken);

            // Theme-specific logo assets are optional. Until variants are added, the host's original logo remains active.
            if (selectedTheme.LogoResourceName is null)
                await context.BrandingManager.RemoveApplicationLogoAsync(Info.PluginIdentifier, cancellationToken);
            else
                await context.BrandingManager.SetApplicationLogoAsync(Info.PluginIdentifier, CreateLogoUri(selectedTheme.LogoResourceName), cancellationToken);

            context.Logger.LogInformation("Applied theme {ThemeName} with {ChromeMode} title-bar chrome", selectedTheme.DisplayName, selectedTheme.ChromeMode);
        }

        private static Uri CreateLogoUri(string resourceName)
        {
            return new Uri($"/ThemePlugin;component/Assets/Logos/{resourceName}", UriKind.Relative);
        }

        private static IReadOnlyDictionary<string, ThemeDefinition> CreateThemes()
        {
            return new Dictionary<string, ThemeDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["Default"] = new("Default (Simulcast Purple)", null, PluginWindowChromeMode.Dark, null),
                ["DefaultRed"] = new("Default Red", "DefaultRed", PluginWindowChromeMode.Dark, "DefaultRed.ico"),
                ["DefaultBlue"] = new("Default Blue", "DefaultBlue", PluginWindowChromeMode.Dark, "DefaultBlue.ico"),
                ["DefaultGreen"] = new("Default Green", "DefaultGreen", PluginWindowChromeMode.Dark, "DefaultGreen.ico"),
                ["DefaultYellow"] = new("Default Yellow", "DefaultYellow", PluginWindowChromeMode.Dark, "DefaultYellow.ico"),
                ["DefaultOrange"] = new("Default Orange", "DefaultOrange", PluginWindowChromeMode.Dark, "DefaultOrange.ico"),
                ["MidnightBlue"] = new("Midnight Blue", "MidnightBlue", PluginWindowChromeMode.Dark, "MidnightBlue.ico"),
                ["EmeraldNight"] = new("Emerald Night", "EmeraldNight", PluginWindowChromeMode.Dark, "EmeraldNight.ico"),
                ["CrimsonNoir"] = new("Crimson Noir", "CrimsonNoir", PluginWindowChromeMode.Dark, "CrimsonNoir.ico"),
                ["AmberGraphite"] = new("Amber Graphite", "AmberGraphite", PluginWindowChromeMode.Dark, "AmberGraphite.ico"),
                ["ArcticBlue"] = new("Arctic Blue", "ArcticBlue", PluginWindowChromeMode.Light, "ArcticBlue.ico"),
                ["MintPaper"] = new("Mint Paper", "MintPaper", PluginWindowChromeMode.Light, "MintPaper.ico"),
                ["RoseQuartz"] = new("Rose Quartz", "RoseQuartz", PluginWindowChromeMode.Light, "RoseQuartz.ico"),
                ["GoldenSand"] = new("Golden Sand", "GoldenSand", PluginWindowChromeMode.Light, "GoldenSand.ico"),
                ["LavenderMist"] = new("Lavender Mist", "LavenderMist", PluginWindowChromeMode.Light, "LavenderMist.ico")
            };
        }

        private sealed record ThemeDefinition(string DisplayName, string? ResourceName, PluginWindowChromeMode ChromeMode, string? LogoResourceName = null);
    }
}
