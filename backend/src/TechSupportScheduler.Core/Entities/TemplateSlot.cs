namespace TechSupportScheduler.Core.Entities;

public class TemplateSlot
{
    public long Id { get; set; }
    public long TemplateId { get; set; }
    public short DayOffset { get; set; }
    public long StationId { get; set; }
    public byte StartHour { get; set; }
    public byte ShiftDurationHours { get; set; } = 10;
    public byte LunchAtHour { get; set; } = 5;
    public byte Headcount { get; set; } = 1;
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public GoldenTemplate Template { get; set; } = null!;
    public Station Station { get; set; } = null!;
    public ICollection<ScheduleEntry> ScheduleEntries { get; set; } = new List<ScheduleEntry>();
}
