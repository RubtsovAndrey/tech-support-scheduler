using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface ITemplateSlotService
{
    Task<List<TemplateSlotDto>> GetByTemplateAsync(long templateId);
    Task<TemplateSlotDto?> GetByIdAsync(long templateId, long slotId);
    Task<TemplateSlotDto> CreateAsync(long templateId, CreateTemplateSlotRequest request);
    Task<List<TemplateSlotDto>> BulkCreateAsync(long templateId, BulkCreateTemplateSlotsRequest request);
    Task<TemplateSlotDto?> UpdateAsync(long templateId, long slotId, UpdateTemplateSlotRequest request);
    Task<bool> DeleteAsync(long templateId, long slotId);
}
