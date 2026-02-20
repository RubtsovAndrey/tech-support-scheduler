using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface IGoogleSheetsService
{
    Task<WishScheduleDto> GetWishScheduleAsync();
    Task<VacationScheduleDto> GetVacationsAsync();
    Task<SkeletonTemplateDto> GetSkeletonTemplateAsync();
    Task<ExportScheduleResponse> ExportScheduleAsync(ExportScheduleRequest request);
    Task<object> DebugRawDataAsync(int startRow, int endRow, int startCol, int endCol);
    Task<object> DebugSheetAsync(string sheetName, int startRow, int endRow, int startCol, int endCol);
}
