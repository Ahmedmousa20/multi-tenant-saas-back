using Microsoft.Extensions.Configuration;

namespace Services.Helper
{
    // "Today" for the business rules (overdue subscriptions, today's orders) is the day in the
    // configured time zone (App:TimeZone), not the UTC day. Dates are stored in UTC.
    public interface IAppClock
    {
        DateTime UtcNow { get; }
        DateOnly Today { get; }

        // The UTC moment at which the given local day starts.
        DateTime StartOfDayUtc(DateOnly day);
    }

    public class AppClock : IAppClock
    {
        private readonly TimeZoneInfo _timeZone;

        public AppClock(IConfiguration configuration)
        {
            var timeZoneId = configuration["App:TimeZone"];
            if (string.IsNullOrWhiteSpace(timeZoneId))
                timeZoneId = "Africa/Cairo";

            _timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }

        public DateTime UtcNow => DateTime.UtcNow;

        public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone));

        public DateTime StartOfDayUtc(DateOnly day)
        {
            var localStart = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            return TimeZoneInfo.ConvertTimeToUtc(localStart, _timeZone);
        }
    }
}
