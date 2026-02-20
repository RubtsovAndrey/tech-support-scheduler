namespace TechSupportScheduler.Core.Entities;

public class ScheduleEntry
{
    public long Id { get; set; }
    public long ScheduleId { get; set; }
    public long EmployeeId { get; set; }
    public long TemplateSlotId { get; set; }
    public short DayOffset { get; set; }
    public byte StartHour { get; set; }
    public long StationId { get; set; }
    public byte ShiftDurationHours { get; set; } = 10;
    public byte LunchAtHour { get; set; } = 5;
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public Schedule Schedule { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public TemplateSlot TemplateSlot { get; set; } = null!;
    public Station Station { get; set; } = null!;
}
