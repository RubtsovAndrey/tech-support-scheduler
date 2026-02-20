namespace TechSupportScheduler.Core.DTOs;

public record StationListDto(
    long Id,
    string Name,
    string StationType,
    string StartType,
    string? Description,
    DateTime CreatedAt
);

public record StationDetailDto(
    long Id,
    string Name,
    string StationType,
    string StartType,
    List<byte>? AllowedStartHours,
    string? Description,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int TemplateSlotsCount
);

public record CreateStationRequest(
    string Name,
    string StationType,
    string StartType,
    List<byte>? AllowedStartHours = null,
    string? Description = null
);

public record UpdateStationRequest(
    string Name,
    string StationType,
    string StartType,
    List<byte>? AllowedStartHours,
    string? Description
);
