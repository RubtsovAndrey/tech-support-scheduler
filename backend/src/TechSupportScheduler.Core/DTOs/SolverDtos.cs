namespace TechSupportScheduler.Core.DTOs;

// ── Request / Response ──

public record RunSolverRequest(int Year, int Month);

public class SolverRunListDto
{
    public long Id { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public bool Success { get; set; }
    public int DurationMs { get; set; }
    public int TotalPenalty { get; set; }
    public int UnfilledShifts { get; set; }
    public int TotalShifts { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SolverResultDto
{
    public bool Success { get; set; }
    public int DurationMs { get; set; }
    public int TotalPenalty { get; set; }
    public int UnfilledShifts { get; set; }
    public int TotalShifts { get; set; }
    public int TotalEmployees { get; set; }
    public double WishFulfillmentPct { get; set; }
    public List<SolverWeekResultDto> Weeks { get; set; } = new();
    public List<SolverLogEntryDto> Logs { get; set; } = new();
    public List<SolverEmployeeStat> EmployeeStats { get; set; } = new();
}

public class SolverWeekResultDto
{
    public int WeekIndex { get; set; }
    public List<SolverEmployeeRowDto> Rows { get; set; } = new();
}

public class SolverEmployeeRowDto
{
    public string EmployeeName { get; set; } = string.Empty;
    public string?[] Cells { get; set; } = new string?[168];
}

public class SolverLogEntryDto
{
    public string Level { get; set; } = "Info";
    public string Category { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? EmployeeName { get; set; }
}

public class SolverEmployeeStat
{
    public string Name { get; set; } = string.Empty;
    public int AssignedShifts { get; set; }
    public int WhitePenalty { get; set; }
    public int BluePenalty { get; set; }
    public int TotalPenalty { get; set; }
    public int WhiteCount { get; set; }
    public int BlueCount { get; set; }
    public double WorkDaysPerWeekAvg { get; set; }
    public int TargetDaysPerWeek { get; set; }
    public int MonthlyHours { get; set; }
}

// ── Internal solver models ──

public class SolverShift
{
    public int Id { get; set; }
    public int WeekIndex { get; set; }
    public int DayOfWeek { get; set; } // 0=Mon..6=Sun — primary (start) day
    public int OriginalRowIndex { get; set; }
    public List<ShiftHour> Hours { get; set; } = new();
    public List<int> CoveredDays { get; set; } = new(); // all days (0-6) this shift spans
    public bool IsEdgeRemainder { get; set; } // true for orphan blocks at schedule boundary
    public int? LinkedShiftId { get; set; } // cross-week partner shift id
    public bool IsCrossWeekContinuation { get; set; } // true for Mon 0-2 tail of a Sun-Mon linked pair
    public bool RequiresChat { get; set; }
    public bool RequiresCalls { get; set; }
    public bool RequiresService { get; set; }
    public string? Brigade { get; set; } // Inferred brigade: MorningService, MorningSub, Day, Evening
}

public class ShiftHour
{
    public int Hour { get; set; } // 0-23
    public string Symbol { get; set; } = string.Empty; // "ч","1","с","у"
    public int DayOfWeek { get; set; } // 0=Mon..6=Sun — actual day this hour falls on
}

public class SolverEmployee
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool CanChat { get; set; }
    public bool CanCalls { get; set; }
    public bool CanService { get; set; }
    public List<string> Brigades { get; set; } = new();
    public int TargetDaysPerWeek { get; set; }
    public int MaxConsecutiveDays { get; set; }
    public bool HasCustomShifts { get; set; }

    // Wish schedule (weekly pattern, 168 bools)
    public bool[] CanWork { get; set; } = Array.Empty<bool>();
    public bool[] WantsToWork { get; set; } = Array.Empty<bool>();

    // Required hours per week: weekIndex -> set of (dayOfWeek, hour)
    public Dictionary<int, HashSet<(int day, int hour)>> RequiredHoursPerWeek { get; set; } = new();
    // Blocked hours per week: weekIndex -> set of (dayOfWeek, hour)
    public Dictionary<int, HashSet<(int day, int hour)>> BlockedHoursPerWeek { get; set; } = new();

    // Convenience: all required hours across all weeks (for compatibility/logging)
    public HashSet<(int day, int hour)> AllRequiredHours { get; set; } = new();
    public HashSet<(int day, int hour)> AllBlockedHours { get; set; } = new();

    // Vacation dates
    public HashSet<DateOnly> VacationDates { get; set; } = new();
}
