namespace TechSupportScheduler.Core.Entities;

public class Employee
{
    public long Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? AllowedRolesJson { get; set; }
    public string? BrigadesJson { get; set; }
    public int SortOrder { get; set; }
    public byte TargetDaysPerWeek { get; set; } = 4;
    public byte MaxConsecutiveDays { get; set; } = 4;
    public bool HasCustomShifts { get; set; } = false;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation properties
    public ICollection<EmployeeConstraint> Constraints { get; set; } = new List<EmployeeConstraint>();
    public ICollection<WeeklyHourConstraint> WeeklyHourConstraints { get; set; } = new List<WeeklyHourConstraint>();
    public ICollection<ScheduleEntry> ScheduleEntries { get; set; } = new List<ScheduleEntry>();
}
