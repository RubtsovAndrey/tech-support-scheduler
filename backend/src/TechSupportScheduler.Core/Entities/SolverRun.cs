namespace TechSupportScheduler.Core.Entities;

public class SolverRun
{
    public long Id { get; set; }
    public int Year { get; set; }
    public int Month { get; set; } // 0-based (from frontend)
    public bool Success { get; set; }
    public int DurationMs { get; set; }
    public int TotalPenalty { get; set; }
    public int UnfilledShifts { get; set; }
    public int TotalShifts { get; set; }
    public string ResultJson { get; set; } = string.Empty; // Full SolverResultDto serialized
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
