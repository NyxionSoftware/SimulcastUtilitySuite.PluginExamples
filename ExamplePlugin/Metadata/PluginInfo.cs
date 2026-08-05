using SimulcastUtility.Plugins.Interfaces;

namespace ExamplePlugin.Metadata
{
    public sealed class PluginInfo : IPluginInfo
    {
        public Guid PluginIdentifier { get; } = Guid.Parse("957d8bd7-562d-49f8-a976-a70bc4c15f28");

        public string Name => "Plugin API Showcase";

        public string Description => "A comprehensive example of Simulcast Utility plugin lifecycle, UI, themes, settings, receiver access, storage, notifications, logging, and asynchronous work.";

        public Version Version => new(1, 0, 0);

        public string Author => "NyxionSoftware";
    }
}
