namespace SupraKit.App;

internal sealed class Reminder
{
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";
    public TimeOnly Time { get; set; }
    public DayOfWeek[] Days { get; set; } = [];
    public bool Loop { get; set; }
    public DateTime? OnceAt { get; set; }
    public DateOnly? LastTrigger { get; set; }
    public DateTime? SnoozeUtc { get; set; }
    public bool Pending { get; set; }
    public bool ShowWindow { get; set; }
    public int? SnoozeMinutes { get; set; }

    public void Snooze(DateTimeOffset now, int minutes)
    {
        Pending = false;
        ShowWindow = false;
        SnoozeMinutes = Math.Clamp(minutes, 1, 1440);
        SnoozeUtc = now.UtcDateTime.AddMinutes(SnoozeMinutes.Value);
    }

    public void ConfigureSchedule(TimeOnly time, DayOfWeek[] days, Reminder? previous, DateTime now)
    {
        Time = time;
        Days = days;
        if (previous != null && previous.Time == time && previous.Days.SequenceEqual(days))
        {
            LastTrigger = previous.LastTrigger;
            OnceAt = previous.OnceAt;
            SnoozeUtc = previous.SnoozeUtc;
            SnoozeMinutes = previous.SnoozeMinutes;
            return;
        }
        if (days.Length == 0)
        {
            var target = now.Date.Add(time.ToTimeSpan());
            OnceAt = target > now ? target : target.AddDays(1);
        }
    }

    public bool Check(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.Date);
        var scheduled = Days.Length == 0
            ? LastTrigger == null && OnceAt <= now.DateTime
            : LastTrigger != today && Days.Contains(now.DayOfWeek)
                && Time.Hour == now.Hour && Time.Minute == now.Minute;
        bool snoozed = SnoozeUtc <= now.UtcDateTime;
        if (!scheduled && !snoozed) return false;
        ShowWindow = snoozed;
        if (!snoozed) SnoozeMinutes = null;
        if (scheduled) LastTrigger = today;
        SnoozeUtc = null;
        Pending = true;
        return true;
    }

    public override string ToString() => $"{Time:HH:mm}   {Name}";
}
