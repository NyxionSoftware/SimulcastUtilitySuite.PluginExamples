using SimulcastUtility.Plugins.Models;

namespace ExamplePlugin.Settings
{
    public sealed class ExamplePluginSettings
    {
        [PluginSetting("Display Name", "Text displayed on the showcase page.", PluginSettingControlType.Text, Group = "General", Order = 0)]
        public string DisplayName { get; set; } = "Plugin Developer";

        [PluginSetting("Sample Number", "Demonstrates a numeric plugin setting.", PluginSettingControlType.Numeric, Group = "General", Order = 1)]
        public int SampleNumber { get; set; } = 10;

        [PluginSetting("Enable Greeting", "Controls whether the plugin posts a greeting when enabled.", PluginSettingControlType.Toggle, Group = "Behavior", Order = 0)]
        public bool EnableGreeting { get; set; } = true;

        [PluginSetting("Confirm Receiver Refresh", "Ask for confirmation before refreshing the selected receiver.", PluginSettingControlType.Checkbox, Group = "Behavior", Order = 1)]
        public bool ConfirmReceiverRefresh { get; set; } = true;

        [PluginSetting("Notification Types", "Select the notification examples exposed on the showcase page.", PluginSettingControlType.MultiCheckbox, Group = "Controls", Order = 0)]
        public List<string> NotificationTypes { get; set; } = new() { "Information", "Success", "Error" };

        [PluginSetting("Preferred Accent", "Select the accent used by the color preview action.", PluginSettingControlType.Dropdown, Group = "Appearance", Order = 0)]
        public string PreferredAccent { get; set; } = "Ocean";

        [PluginSetting("Enabled Demonstrations", "Drag demonstrations into the enabled list.", PluginSettingControlType.SideBySideList, Group = "Controls", Order = 1, SelectedItemsName = "Enabled")]
        public List<string> EnabledDemonstrations { get; set; } = new() { "Notifications", "Receiver Query", "Async Task", "Data Store", "Modal" };
    }
}
