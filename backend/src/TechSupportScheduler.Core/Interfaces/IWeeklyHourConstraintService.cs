using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface IWeeklyHourConstraintService
{
    Task<List<WeeklyHourConstraintDto>> GetAllAsync();
    Task<WeeklyHourConstraintDto?> ToggleAsync(ToggleWeeklyConstraintRequest request);
    Task<List<WeeklyHourConstraintDto?>> BulkToggleAsync(BulkToggleWeeklyConstraintRequest request);
    Task<int> CopyWeekAsync(CopyWeekConstraintsRequest request);
}
