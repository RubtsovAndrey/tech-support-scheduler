namespace TechSupportScheduler.Core.Entities;

public class Station
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public StationType StationType { get; set; }
    public StartType StartType { get; set; }
    public string? AllowedStartHoursJson { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation properties
    public ICollection<TemplateSlot> TemplateSlots { get; set; } = new List<TemplateSlot>();
    public ICollection<ScheduleEntry> ScheduleEntries { get; set; } = new List<ScheduleEntry>();
}

public enum StationType
{
    Chat,
    Calls,
    Service
}

public enum StartType
{
    Floating,
    Fixed,
    Auto
}
