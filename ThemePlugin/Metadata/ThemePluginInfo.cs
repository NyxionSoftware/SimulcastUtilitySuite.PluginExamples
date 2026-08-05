using SimulcastUtility.Plugins.Interfaces;

namespace ThemePlugin.Metadata
{
    /// <summary>The identifier must remain permanent so the host can associate saved settings with this plugin.</summary>
    public sealed class ThemePluginInfo : IPluginInfo
    {
        public Guid PluginIdentifier { get; } = Guid.Parse("dd13024c-259d-4466-b17a-e24b840d84de");
        public string Name => "Simulcast Theme Collection";
        public string Description => "Adds fourteen complete light and dark themes plus the original Simulcast Utility default.";
        public Version Version => new(1, 0, 0);
        public string Author => "NyxionSoftware";
    }
}
