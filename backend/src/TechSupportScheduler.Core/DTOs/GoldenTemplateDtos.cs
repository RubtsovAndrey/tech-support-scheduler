namespace TechSupportScheduler.Core.DTOs;

public record GoldenTemplateListDto(
    long Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    byte WeeksCount,
    bool IsActive,
    string? GoogleSheetId,
    int SlotsCount,
    DateTime CreatedAt
);

public record GoldenTemplateDetailDto(
    long Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    byte WeeksCount,
    bool IsActive,
    string? GoogleSheetId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    List<TemplateSlotDto> Slots
);

public record CreateGoldenTemplateRequest(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    byte WeeksCount = 6,
    string? GoogleSheetId = null
);

public record UpdateGoldenTemplateRequest(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    byte WeeksCount,
    bool IsActive,
    string? GoogleSheetId
);
