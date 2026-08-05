using RTNPlugin.Models;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace RTNPlugin.Services
{
    /// <summary>
    /// Downloads and parses the public RTN schedule. The service owns its HttpClient and daily cache,
    /// so the plugin must dispose it during DisableAsync before the assembly can be unloaded.
    /// </summary>
    public sealed class RtnScheduleService : IDisposable
    {
        private const string ScheduleUrl = "https://www.rtn.tv/rcnschedule/rcnschedule.aspx";
        private static readonly Regex ScheduleTableExpression = new("<table[^>]*id=[\"']MainContent_tblScheduleList[\"'][^>]*>(?<content>.*?)</table>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex RowExpression = new("<tr[^>]*>(?<content>.*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex CellExpression = new("<td[^>]*>(?<content>.*?)</td>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex TagExpression = new("<[^>]+>", RegexOptions.Compiled);
        private readonly HttpClient _httpClient = new();
        private DateOnly? _cachedDate;
        private IReadOnlyList<RtnScheduleEntry> _cachedEntries = Array.Empty<RtnScheduleEntry>();

        public RtnScheduleService()
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("SimulcastUtility-RTNPlugin/1.0");
        }

        public async Task<IReadOnlyList<RtnScheduleEntry>> GetTodayAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
        {
            // RTN publishes its schedule in Eastern Time. Convert only for display after parsing so
            // event matching remains correct for users running Simulcast Utility in another time zone.
            TimeZoneInfo easternTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            DateTimeOffset easternNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, easternTimeZone);
            DateOnly scheduleDate = DateOnly.FromDateTime(easternNow.Date);

            if (!forceRefresh && _cachedDate == scheduleDate)
                return _cachedEntries;

            string html = await _httpClient.GetStringAsync(ScheduleUrl, cancellationToken);
            IReadOnlyList<RtnScheduleEntry> entries = ParseSchedule(html, scheduleDate, easternTimeZone);

            if (entries.Count == 0)
                throw new InvalidDataException("RTN returned a schedule page, but no schedule entries could be read.");

            _cachedDate = scheduleDate;
            _cachedEntries = entries;
            return entries;
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }

        private static IReadOnlyList<RtnScheduleEntry> ParseSchedule(string html, DateOnly scheduleDate, TimeZoneInfo easternTimeZone)
        {
            // This parser intentionally targets the schedule table rather than treating arbitrary
            // page tables as receiver events. Production plugins should fail closed when markup changes.
            Match tableMatch = ScheduleTableExpression.Match(html);

            if (!tableMatch.Success)
                return Array.Empty<RtnScheduleEntry>();

            List<RtnScheduleEntry> entries = new();

            foreach (Match rowMatch in RowExpression.Matches(tableMatch.Groups["content"].Value))
            {
                string[] cells = CellExpression.Matches(rowMatch.Groups["content"].Value).Select(match => CleanText(match.Groups["content"].Value)).ToArray();

                if (cells.Length != 4 || !int.TryParse(cells[0], out int channel) || channel is < 1 or > 50)
                    continue;

                if (!TryParseTime(cells[2], out TimeOnly startTime) || !TryParseDuration(cells[3], out TimeSpan duration))
                    continue;

                DateTime startDateTime = scheduleDate.ToDateTime(startTime, DateTimeKind.Unspecified);
                DateTimeOffset start = new(startDateTime, easternTimeZone.GetUtcOffset(startDateTime));

                entries.Add(new RtnScheduleEntry
                {
                    Channel = channel,
                    EventName = cells[1],
                    StartTime = start,
                    EndTime = start.Add(duration)
                });
            }

            return entries.OrderBy(entry => entry.StartTime).ThenBy(entry => entry.Channel).ToArray();
        }

        private static bool TryParseTime(string value, out TimeOnly time)
        {
            string normalizedValue = value.Replace(".", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
            return TimeOnly.TryParseExact(normalizedValue, "h:mm tt", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        }

        private static bool TryParseDuration(string value, out TimeSpan duration)
        {
            duration = default;
            string[] parts = value.Split(':');
            return parts.Length == 2 && int.TryParse(parts[0], out int hours) && int.TryParse(parts[1], out int minutes) && hours >= 0 && minutes is >= 0 and < 60 && (duration = TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes)) > TimeSpan.Zero;
        }

        private static string CleanText(string html)
        {
            return WebUtility.HtmlDecode(TagExpression.Replace(html, string.Empty)).Replace("\u00A0", " ").Trim();
        }
    }
}
