namespace TechSupportScheduler.Core.Entities;

public class EmployeeSkill
{
    public long Id { get; set; }
    public long EmployeeId { get; set; }
    public long StationId { get; set; }
    public Proficiency Proficiency { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public Employee Employee { get; set; } = null!;
    public Station Station { get; set; } = null!;
}

public enum Proficiency
{
    Junior,
    Mid,
    Senior
}
