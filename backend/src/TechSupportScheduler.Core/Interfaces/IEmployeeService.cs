using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface IEmployeeService
{
    Task<List<EmployeeListDto>> GetAllAsync(bool activeOnly = true);
    Task<EmployeeDetailDto?> GetByIdAsync(long id);
    Task<EmployeeDetailDto> CreateAsync(CreateEmployeeRequest request);
    Task<EmployeeDetailDto?> UpdateAsync(long id, UpdateEmployeeRequest request);
    Task<bool> ArchiveAsync(long id);
    Task<bool> RestoreAsync(long id);
    Task<bool> DeleteAsync(long id);
    Task<SyncEmployeesResponse> SyncFromNamesAsync(List<string> fullNames);
}
