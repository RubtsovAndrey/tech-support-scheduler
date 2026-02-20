namespace TechSupportScheduler.Core.Entities;

public class SolverLog
{
    public long Id { get; set; }
    public long ScheduleId { get; set; }
    public LogLevel LogLevel { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public long? EmployeeId { get; set; }
    public short? DayOffset { get; set; }
    public string? DetailsJson { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public Schedule Schedule { get; set; } = null!;
    public Employee? Employee { get; set; }
}

public enum LogLevel
{
    Info,
    Warning,
    Error
}
