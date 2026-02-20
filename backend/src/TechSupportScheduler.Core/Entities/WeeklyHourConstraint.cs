namespace TechSupportScheduler.Core.Entities;

public class WeeklyHourConstraint
{
    public long Id { get; set; }
    public long EmployeeId { get; set; }
    public byte WeekIndex { get; set; }  // 0-5
    public byte DayOfWeek { get; set; }  // 0=Mon, 1=Tue, ... 6=Sun
    public byte Hour { get; set; }       // 0-23
    public ConstraintType ConstraintType { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation
    public Employee Employee { get; set; } = null!;
}
