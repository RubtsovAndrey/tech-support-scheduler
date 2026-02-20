using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;

namespace TechSupportScheduler.Infrastructure.Services;

public class EmployeeConstraintService : IEmployeeConstraintService
{
    private readonly AppDbContext _db;

    public EmployeeConstraintService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<EmployeeConstraintDto>> GetByTemplateAsync(long templateId, long? employeeId = null)
    {
        var query = _db.EmployeeConstraints
            .Include(c => c.Employee)
            .Where(c => c.TemplateId == templateId);

        if (employeeId.HasValue)
            query = query.Where(c => c.EmployeeId == employeeId.Value);

        return await query
            .OrderBy(c => c.DayOffset)
            .ThenBy(c => c.Employee.LastName)
            .Select(c => new EmployeeConstraintDto(
                c.Id,
                c.TemplateId,
                c.EmployeeId,
                c.Employee.FirstName,
                c.Employee.LastName,
                c.DayOffset,
                c.ConstraintType.ToString(),
                c.Reason,
                c.CreatedAt,
                c.UpdatedAt
            ))
            .ToListAsync();
    }

    public async Task<EmployeeConstraintDto?> GetByIdAsync(long templateId, long constraintId)
    {
        var constraint = await _db.EmployeeConstraints
            .Include(c => c.Employee)
            .FirstOrDefaultAsync(c => c.Id == constraintId && c.TemplateId == templateId);

        if (constraint is null)
            return null;

        return MapToDto(constraint);
    }

    public async Task<EmployeeConstraintDto> CreateAsync(long templateId, CreateEmployeeConstraintRequest request)
    {
        await ValidateTemplateExists(templateId);
        await ValidateEmployeeExists(request.EmployeeId);

        if (!Enum.TryParse<ConstraintType>(request.ConstraintType, true, out var constraintType))
            throw new ArgumentException($"Invalid ConstraintType: {request.ConstraintType}. Use 'Required' or 'Blocked'.");

        var constraint = new EmployeeConstraint
        {
            TemplateId = templateId,
            EmployeeId = request.EmployeeId,
            DayOffset = request.DayOffset,
            ConstraintType = constraintType,
            Reason = request.Reason,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.EmployeeConstraints.Add(constraint);
        await _db.SaveChangesAsync();

        await _db.Entry(constraint).Reference(c => c.Employee).LoadAsync();
        return MapToDto(constraint);
    }

    public async Task<List<EmployeeConstraintDto>> BulkCreateAsync(long templateId, BulkCreateEmployeeConstraintsRequest request)
    {
        await ValidateTemplateExists(templateId);

        var employeeIds = request.Constraints.Select(c => c.EmployeeId).Distinct().ToList();
        var existingEmployeeIds = await _db.Employees
            .Where(e => employeeIds.Contains(e.Id))
            .Select(e => e.Id)
            .ToListAsync();

        var missingIds = employeeIds.Except(existingEmployeeIds).ToList();
        if (missingIds.Any())
            throw new ArgumentException($"Employees not found: {string.Join(", ", missingIds)}");

        var constraints = new List<EmployeeConstraint>();
        foreach (var req in request.Constraints)
        {
            if (!Enum.TryParse<ConstraintType>(req.ConstraintType, true, out var constraintType))
                throw new ArgumentException($"Invalid ConstraintType: {req.ConstraintType}. Use 'Required' or 'Blocked'.");

            constraints.Add(new EmployeeConstraint
            {
                TemplateId = templateId,
                EmployeeId = req.EmployeeId,
                DayOffset = req.DayOffset,
                ConstraintType = constraintType,
                Reason = req.Reason,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
        }

        _db.EmployeeConstraints.AddRange(constraints);
        await _db.SaveChangesAsync();

        var constraintIds = constraints.Select(c => c.Id).ToList();
        var result = await _db.EmployeeConstraints
            .Include(c => c.Employee)
            .Where(c => constraintIds.Contains(c.Id))
            .OrderBy(c => c.DayOffset)
            .ThenBy(c => c.Employee.LastName)
            .ToListAsync();

        return result.Select(MapToDto).ToList();
    }

    public async Task<EmployeeConstraintDto?> UpdateAsync(long templateId, long constraintId, UpdateEmployeeConstraintRequest request)
    {
        var constraint = await _db.EmployeeConstraints
            .Include(c => c.Employee)
            .FirstOrDefaultAsync(c => c.Id == constraintId && c.TemplateId == templateId);

        if (constraint is null)
            return null;

        if (!Enum.TryParse<ConstraintType>(request.ConstraintType, true, out var constraintType))
            throw new ArgumentException($"Invalid ConstraintType: {request.ConstraintType}. Use 'Required' or 'Blocked'.");

        constraint.ConstraintType = constraintType;
        constraint.Reason = request.Reason;
        constraint.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapToDto(constraint);
    }

    public async Task<bool> DeleteAsync(long templateId, long constraintId)
    {
        var constraint = await _db.EmployeeConstraints
            .FirstOrDefaultAsync(c => c.Id == constraintId && c.TemplateId == templateId);

        if (constraint is null)
            return false;

        _db.EmployeeConstraints.Remove(constraint);
        await _db.SaveChangesAsync();

        return true;
    }

    private async Task ValidateTemplateExists(long templateId)
    {
        var exists = await _db.GoldenTemplates.AnyAsync(t => t.Id == templateId);
        if (!exists)
            throw new ArgumentException($"Template with id {templateId} not found");
    }

    private async Task ValidateEmployeeExists(long employeeId)
    {
        var exists = await _db.Employees.AnyAsync(e => e.Id == employeeId);
        if (!exists)
            throw new ArgumentException($"Employee with id {employeeId} not found");
    }

    private static EmployeeConstraintDto MapToDto(EmployeeConstraint constraint)
    {
        return new EmployeeConstraintDto(
            constraint.Id,
            constraint.TemplateId,
            constraint.EmployeeId,
            constraint.Employee?.FirstName ?? "",
            constraint.Employee?.LastName ?? "",
            constraint.DayOffset,
            constraint.ConstraintType.ToString(),
            constraint.Reason,
            constraint.CreatedAt,
            constraint.UpdatedAt
        );
    }
}
