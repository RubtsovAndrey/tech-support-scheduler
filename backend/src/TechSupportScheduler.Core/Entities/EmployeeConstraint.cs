namespace TechSupportScheduler.Core.Entities;

public class EmployeeConstraint
{
    public long Id { get; set; }
    public long TemplateId { get; set; }
    public long EmployeeId { get; set; }
    public short DayOffset { get; set; }
    public ConstraintType ConstraintType { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation properties
    public GoldenTemplate Template { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}

public enum ConstraintType
{
    Required,
    Blocked
}
