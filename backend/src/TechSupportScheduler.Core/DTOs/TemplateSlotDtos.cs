namespace TechSupportScheduler.Core.DTOs;

public record TemplateSlotDto(
    long Id,
    long TemplateId,
    short DayOffset,
    long StationId,
    string StationName,
    byte StartHour,
    byte ShiftDurationHours,
    byte LunchAtHour,
    byte Headcount,
    DateTime CreatedAt
);

public record CreateTemplateSlotRequest(
    short DayOffset,
    long StationId,
    byte StartHour,
    byte ShiftDurationHours = 10,
    byte LunchAtHour = 5,
    byte Headcount = 1
);

public record UpdateTemplateSlotRequest(
    short DayOffset,
    long StationId,
    byte StartHour,
    byte ShiftDurationHours,
    byte LunchAtHour,
    byte Headcount
);

public record BulkCreateTemplateSlotsRequest(
    List<CreateTemplateSlotRequest> Slots
);
