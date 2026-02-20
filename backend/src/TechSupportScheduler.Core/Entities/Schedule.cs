namespace TechSupportScheduler.Core.Entities;

public class Schedule
{
    public long Id { get; set; }
    public long TemplateId { get; set; }
    public ScheduleStatus Status { get; set; } = ScheduleStatus.Pending;
    public int? SolverDurationMs { get; set; }
    public int? TotalViolations { get; set; }
    public decimal? CoverageScore { get; set; }
    public string? GoogleSheetId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    // Navigation properties
    public GoldenTemplate Template { get; set; } = null!;
    public ICollection<ScheduleEntry> Entries { get; set; } = new List<ScheduleEntry>();
    public ICollection<SolverLog> SolverLogs { get; set; } = new List<SolverLog>();
}

public enum ScheduleStatus
{
    Pending,
    Running,
    Completed,
    Failed
}
