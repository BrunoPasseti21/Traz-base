namespace SupraKit.App;

internal sealed class Reminder
{
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";
    public TimeOnly Time { get; set; }
    public DayOfWeek[] Days { get; set; } = [];
    public bool Loop { get; set; }
    public DateOnly? LastTrigger { get; set; }
    public DateTime? SnoozeUtc { get; set; }
    public bool Pending { get; set; }

    public bool Check(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.Date);
        var scheduled = LastTrigger != today && Days.Contains(now.DayOfWeek)
            && Time.Hour == now.Hour && Time.Minute == now.Minute;
        if (!scheduled && !(SnoozeUtc <= now.UtcDateTime)) return false;
        if (scheduled) LastTrigger = today;
        SnoozeUtc = null;
        Pending = true;
        return true;
    }

    public override string ToString() => $"{Time:HH:mm}   {Name}";
}
