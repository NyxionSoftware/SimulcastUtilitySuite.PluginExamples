using SimulcastUtility.Plugins.Interfaces;

namespace RTNPlugin
{
    /// <summary>
    /// Static metadata read by Simulcast Utility before the plugin is enabled.
    /// Keep the identifier permanent across releases so saved enabled-state and settings remain associated.
    /// </summary>
    public sealed class RtnPluginInfo : IPluginInfo
    {
        public Guid PluginIdentifier { get; } = Guid.Parse("6d49d836-67cc-4e8a-a0f8-ef24c5be5d20");

        public string Name => "RTN Scheduling Plugin";

        public string Description => "Displays the daily RTN schedule and integrates it with configured receivers.";

        public Version Version => new(1, 0, 0);

        public string Author => "NyxionSoftware";
    }
}
