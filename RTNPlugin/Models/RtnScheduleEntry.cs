namespace RTNPlugin.Models
{
    /// <summary>
    /// Immutable schedule data consumed by the grid, now-playing override, and Feeling Lucky selection logic.
    /// Calculated display properties keep date formatting out of the XAML code-behind.
    /// </summary>
    public sealed class RtnScheduleEntry
    {
        public int Channel { get; init; }

        public string EventName { get; init; } = string.Empty;

        public DateTimeOffset StartTime { get; init; }

        public DateTimeOffset EndTime { get; init; }

        public string StartTimeText => StartTime.ToLocalTime().ToString("h:mm tt");

        public string EndTimeText => EndTime.ToLocalTime().ToString("h:mm tt");

        public string TimeRangeText => $"{StartTimeText} - {EndTimeText}";

        public string DurationText => (EndTime - StartTime).ToString(@"h\:mm");
    }
}
