namespace Planetarium.Web.Components.Shared;

/// <summary>How the list pages show dates, sizes and schedules.</summary>
public static class Format
{
    public static string Date(DateTime utc) => utc.ToLocalTime().ToString("yyyy-MM-dd");

    public static string DateTime(DateTime utc) => utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0} MB",
        _ => $"{bytes / 1024.0:0} KB",
    };

    private static readonly string[] Days = ["Sundays", "Mondays", "Tuesdays", "Wednesdays", "Thursdays", "Fridays", "Saturdays"];

    /// <summary>
    /// A cron expression in words for the simple daily and weekly forms ("0 4 * * 1" = "Mondays at 04:00");
    /// null for anything else, which is then shown as it is.
    /// </summary>
    public static string? Cron(string cron)
    {
        var parts = cron.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5 || parts[2] != "*" || parts[3] != "*"
            || !int.TryParse(parts[0], out var minute) || minute is < 0 or > 59
            || !int.TryParse(parts[1], out var hour) || hour is < 0 or > 23)
        {
            return null;
        }

        var time = $"{hour:00}:{minute:00}";
        if (parts[4] == "*")
        {
            return $"Daily at {time}";
        }

        return int.TryParse(parts[4], out var day) && day is >= 0 and <= 7 ? $"{Days[day % 7]} at {time}" : null;
    }
}
