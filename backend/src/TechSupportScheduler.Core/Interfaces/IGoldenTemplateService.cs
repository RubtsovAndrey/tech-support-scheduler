using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface IGoldenTemplateService
{
    Task<List<GoldenTemplateListDto>> GetAllAsync(bool activeOnly = true);
    Task<GoldenTemplateDetailDto?> GetByIdAsync(long id);
    Task<GoldenTemplateDetailDto> CreateAsync(CreateGoldenTemplateRequest request);
    Task<GoldenTemplateDetailDto?> UpdateAsync(long id, UpdateGoldenTemplateRequest request);
    Task<bool> DeleteAsync(long id);
}
