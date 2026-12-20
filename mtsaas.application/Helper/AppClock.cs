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

        // The local day of a UTC moment.
        DateOnly ToLocalDate(DateTime utc);

        // The local date and time of a UTC moment.
        DateTime ToLocalTime(DateTime utc);
    }

    public class AppClock : IAppClock
    {
        private readonly TimeZoneInfo _timeZone;

        public AppClock(IConfiguration configuration)
        {
            var timeZoneId = configuration["App:TimeZone"];
            if (string.IsNullOrWhiteSpace(timeZoneId))
                timeZoneId = "Africa/Cairo";

            try
            {
                _timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException) when (timeZoneId == "Africa/Cairo")
            {
                // Windows servers without the IANA names (ICU): the Windows name of the same zone
                _timeZone = TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
            }
        }

        public DateTime UtcNow => DateTime.UtcNow;

        public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone));

        public DateTime StartOfDayUtc(DateOnly day)
        {
            var localStart = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            return TimeZoneInfo.ConvertTimeToUtc(localStart, _timeZone);
        }

        public DateTime ToLocalTime(DateTime utc)
            => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone);

        public DateOnly ToLocalDate(DateTime utc)
            => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone));
    }
}
