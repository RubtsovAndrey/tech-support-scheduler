using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface IEmployeeConstraintService
{
    Task<List<EmployeeConstraintDto>> GetByTemplateAsync(long templateId, long? employeeId = null);
    Task<EmployeeConstraintDto?> GetByIdAsync(long templateId, long constraintId);
    Task<EmployeeConstraintDto> CreateAsync(long templateId, CreateEmployeeConstraintRequest request);
    Task<List<EmployeeConstraintDto>> BulkCreateAsync(long templateId, BulkCreateEmployeeConstraintsRequest request);
    Task<EmployeeConstraintDto?> UpdateAsync(long templateId, long constraintId, UpdateEmployeeConstraintRequest request);
    Task<bool> DeleteAsync(long templateId, long constraintId);
}
