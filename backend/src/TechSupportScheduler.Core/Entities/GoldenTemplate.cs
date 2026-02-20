namespace TechSupportScheduler.Core.Entities;

public class GoldenTemplate
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public byte WeeksCount { get; set; } = 6;
    public bool IsActive { get; set; } = true;
    public string? GoogleSheetId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation properties
    public ICollection<TemplateSlot> Slots { get; set; } = new List<TemplateSlot>();
    public ICollection<EmployeeConstraint> EmployeeConstraints { get; set; } = new List<EmployeeConstraint>();
    public ICollection<Schedule> Schedules { get; set; } = new List<Schedule>();
}
