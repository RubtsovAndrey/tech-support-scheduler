namespace TechSupportScheduler.Core.DTOs;

public record EmployeeConstraintDto(
    long Id,
    long TemplateId,
    long EmployeeId,
    string EmployeeFirstName,
    string EmployeeLastName,
    short DayOffset,
    string ConstraintType,
    string? Reason,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record CreateEmployeeConstraintRequest(
    long EmployeeId,
    short DayOffset,
    string ConstraintType,
    string? Reason = null
);

public record UpdateEmployeeConstraintRequest(
    string ConstraintType,
    string? Reason
);

public record BulkCreateEmployeeConstraintsRequest(
    List<CreateEmployeeConstraintRequest> Constraints
);
