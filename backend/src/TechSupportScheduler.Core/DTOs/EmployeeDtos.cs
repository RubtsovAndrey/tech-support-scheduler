namespace TechSupportScheduler.Core.DTOs;

public record EmployeeListDto(
    long Id,
    string FirstName,
    string LastName,
    List<string> AllowedRoles,
    List<string> Brigades,
    int SortOrder,
    byte TargetDaysPerWeek,
    byte MaxConsecutiveDays,
    bool HasCustomShifts,
    bool IsActive,
    DateTime CreatedAt
);

public record EmployeeDetailDto(
    long Id,
    string FirstName,
    string LastName,
    List<string> AllowedRoles,
    List<string> Brigades,
    int SortOrder,
    byte TargetDaysPerWeek,
    byte MaxConsecutiveDays,
    bool HasCustomShifts,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record CreateEmployeeRequest(
    string FirstName,
    string LastName,
    List<string>? AllowedRoles = null,
    List<string>? Brigades = null,
    byte TargetDaysPerWeek = 4,
    byte MaxConsecutiveDays = 4
);

public record UpdateEmployeeRequest(
    string FirstName,
    string LastName,
    List<string>? AllowedRoles,
    List<string>? Brigades,
    byte TargetDaysPerWeek,
    byte MaxConsecutiveDays,
    bool HasCustomShifts,
    bool IsActive
);

public record SyncEmployeesResponse(
    int Created,
    int AlreadyExist,
    List<string> CreatedNames
);
