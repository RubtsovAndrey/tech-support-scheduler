using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;

namespace TechSupportScheduler.Infrastructure.Services;

public class WeeklyHourConstraintService : IWeeklyHourConstraintService
{
    private readonly AppDbContext _db;

    public WeeklyHourConstraintService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<WeeklyHourConstraintDto>> GetAllAsync()
    {
        return await _db.WeeklyHourConstraints
            .OrderBy(c => c.EmployeeId)
            .ThenBy(c => c.WeekIndex)
            .ThenBy(c => c.DayOfWeek)
            .ThenBy(c => c.Hour)
            .Select(c => new WeeklyHourConstraintDto(
                c.Id, c.EmployeeId, c.WeekIndex, c.DayOfWeek, c.Hour, c.ConstraintType.ToString()
            ))
            .ToListAsync();
    }

    public async Task<WeeklyHourConstraintDto?> ToggleAsync(ToggleWeeklyConstraintRequest request)
    {
        if (!Enum.TryParse<ConstraintType>(request.ConstraintType, true, out var type))
            throw new ArgumentException($"Invalid ConstraintType: {request.ConstraintType}");

        var existing = await _db.WeeklyHourConstraints
            .FirstOrDefaultAsync(c =>
                c.EmployeeId == request.EmployeeId &&
                c.WeekIndex == request.WeekIndex &&
                c.DayOfWeek == request.DayOfWeek &&
                c.Hour == request.Hour);

        if (existing is not null)
        {
            if (existing.ConstraintType == type)
            {
                _db.WeeklyHourConstraints.Remove(existing);
                await _db.SaveChangesAsync();
                return null;
            }
            existing.ConstraintType = type;
            existing.CreatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return new WeeklyHourConstraintDto(existing.Id, existing.EmployeeId, existing.WeekIndex, existing.DayOfWeek, existing.Hour, existing.ConstraintType.ToString());
        }

        var constraint = new WeeklyHourConstraint
        {
            EmployeeId = request.EmployeeId,
            WeekIndex = request.WeekIndex,
            DayOfWeek = request.DayOfWeek,
            Hour = request.Hour,
            ConstraintType = type,
            CreatedAt = DateTime.UtcNow,
        };
        _db.WeeklyHourConstraints.Add(constraint);
        await _db.SaveChangesAsync();
        return new WeeklyHourConstraintDto(constraint.Id, constraint.EmployeeId, constraint.WeekIndex, constraint.DayOfWeek, constraint.Hour, constraint.ConstraintType.ToString());
    }

    public async Task<List<WeeklyHourConstraintDto?>> BulkToggleAsync(BulkToggleWeeklyConstraintRequest request)
    {
        var results = new List<WeeklyHourConstraintDto?>();
        foreach (var item in request.Items)
        {
            results.Add(await ToggleAsync(item));
        }
        return results;
    }

    public async Task<int> CopyWeekAsync(CopyWeekConstraintsRequest request)
    {
        var sourceConstraints = await _db.WeeklyHourConstraints
            .Where(c => c.WeekIndex == request.SourceWeek)
            .ToListAsync();

        int created = 0;
        foreach (var targetWeek in request.TargetWeeks)
        {
            // Remove existing constraints in target week
            var existing = await _db.WeeklyHourConstraints
                .Where(c => c.WeekIndex == targetWeek)
                .ToListAsync();
            _db.WeeklyHourConstraints.RemoveRange(existing);

            // Copy source to target
            foreach (var src in sourceConstraints)
            {
                _db.WeeklyHourConstraints.Add(new WeeklyHourConstraint
                {
                    EmployeeId = src.EmployeeId,
                    WeekIndex = targetWeek,
                    DayOfWeek = src.DayOfWeek,
                    Hour = src.Hour,
                    ConstraintType = src.ConstraintType,
                    CreatedAt = DateTime.UtcNow,
                });
                created++;
            }
        }

        await _db.SaveChangesAsync();
        return created;
    }
}
