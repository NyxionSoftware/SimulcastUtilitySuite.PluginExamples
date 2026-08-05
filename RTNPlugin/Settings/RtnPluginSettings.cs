using SimulcastUtility.Plugins.Models;

namespace RTNPlugin.Settings
{
    /// <summary>
    /// Public settable properties are populated and persisted by the host settings system. The attributes
    /// define labels, descriptions, control types, grouping, and display order without plugin-owned settings UI.
    /// </summary>
    public sealed class RtnPluginSettings
    {
        [PluginSetting("Use RTN Schedule for Now Playing", "Replace the receiver EPG title and time with the closest RTN schedule entry.", PluginSettingControlType.Toggle, Group = "Now Playing", Order = 1)]
        public bool UseRtnScheduleForNowPlaying { get; set; }

        [PluginSetting("Event Filter Mode", "Choose whether selected event titles are hidden or exclusively shown in the RTN schedule.", PluginSettingControlType.Dropdown, Group = "Schedule Filtering", Order = 1)]
        public string EventFilterMode { get; set; } = "Off";

        [PluginSetting("Event Titles", "Drag titles from unused into the blacklist / whitelist list.", PluginSettingControlType.SideBySideList, Group = "Schedule Filtering", Order = 2, SelectedItemsName = "BLACKLIST / WHITELIST")]
        public List<string> FilteredEventTitles { get; set; } = new();
    }
}
