using SimulcastUtility.Plugins.Models;

namespace ThemePlugin.Settings
{
    /// <summary>
    /// The host renders this attributed property as a dropdown with a plugin-owned preview and persists the selected key in plugin data.
    /// Plugins should store stable keys rather than display names so labels can change without losing settings.
    /// </summary>
    public sealed class ThemePluginSettings
    {
        [PluginSetting("Application theme", "Choose a complete light or dark color palette for Simulcast Utility.", PluginSettingControlType.ThemeSelection, Group = "Appearance", Order = 1)]
        public string ApplicationTheme { get; set; } = "Default";
    }
}
