namespace TechSupportScheduler.Core.DTOs;

public record WeeklyHourConstraintDto(
    long Id,
    long EmployeeId,
    byte WeekIndex,
    byte DayOfWeek,
    byte Hour,
    string ConstraintType
);

public record ToggleWeeklyConstraintRequest(
    long EmployeeId,
    byte WeekIndex,
    byte DayOfWeek,
    byte Hour,
    string ConstraintType   // "Required" or "Blocked"
);

public record BulkToggleWeeklyConstraintRequest(
    List<ToggleWeeklyConstraintRequest> Items
);

public record CopyWeekConstraintsRequest(
    byte SourceWeek,
    List<byte> TargetWeeks
);
