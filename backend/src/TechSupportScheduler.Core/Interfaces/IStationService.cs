using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface IStationService
{
    Task<List<StationListDto>> GetAllAsync();
    Task<StationDetailDto?> GetByIdAsync(long id);
    Task<StationDetailDto> CreateAsync(CreateStationRequest request);
    Task<StationDetailDto?> UpdateAsync(long id, UpdateStationRequest request);
    Task<bool> DeleteAsync(long id);
}
