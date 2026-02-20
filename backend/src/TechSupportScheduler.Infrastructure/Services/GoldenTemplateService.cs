using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;

namespace TechSupportScheduler.Infrastructure.Services;

public class GoldenTemplateService : IGoldenTemplateService
{
    private readonly AppDbContext _db;

    public GoldenTemplateService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<GoldenTemplateListDto>> GetAllAsync(bool activeOnly = true)
    {
        var query = _db.GoldenTemplates.AsQueryable();

        if (activeOnly)
            query = query.Where(t => t.IsActive);

        return await query
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new GoldenTemplateListDto(
                t.Id,
                t.Name,
                t.StartDate,
                t.EndDate,
                t.WeeksCount,
                t.IsActive,
                t.GoogleSheetId,
                t.Slots.Count,
                t.CreatedAt
            ))
            .ToListAsync();
    }

    public async Task<GoldenTemplateDetailDto?> GetByIdAsync(long id)
    {
        var template = await _db.GoldenTemplates
            .Include(t => t.Slots)
                .ThenInclude(s => s.Station)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (template is null)
            return null;

        return MapToDetailDto(template);
    }

    public async Task<GoldenTemplateDetailDto> CreateAsync(CreateGoldenTemplateRequest request)
    {
        var template = new GoldenTemplate
        {
            Name = request.Name,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            WeeksCount = request.WeeksCount,
            IsActive = true,
            GoogleSheetId = request.GoogleSheetId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.GoldenTemplates.Add(template);
        await _db.SaveChangesAsync();

        return MapToDetailDto(template);
    }

    public async Task<GoldenTemplateDetailDto?> UpdateAsync(long id, UpdateGoldenTemplateRequest request)
    {
        var template = await _db.GoldenTemplates
            .Include(t => t.Slots)
                .ThenInclude(s => s.Station)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (template is null)
            return null;

        template.Name = request.Name;
        template.StartDate = request.StartDate;
        template.EndDate = request.EndDate;
        template.WeeksCount = request.WeeksCount;
        template.IsActive = request.IsActive;
        template.GoogleSheetId = request.GoogleSheetId;
        template.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapToDetailDto(template);
    }

    public async Task<bool> DeleteAsync(long id)
    {
        var template = await _db.GoldenTemplates
            .Include(t => t.Schedules)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (template is null)
            return false;

        if (template.Schedules.Any())
            throw new InvalidOperationException(
                "Cannot delete template that has associated schedules.");

        _db.GoldenTemplates.Remove(template);
        await _db.SaveChangesAsync();

        return true;
    }

    private static GoldenTemplateDetailDto MapToDetailDto(GoldenTemplate template)
    {
        return new GoldenTemplateDetailDto(
            template.Id,
            template.Name,
            template.StartDate,
            template.EndDate,
            template.WeeksCount,
            template.IsActive,
            template.GoogleSheetId,
            template.CreatedAt,
            template.UpdatedAt,
            template.Slots
                .OrderBy(s => s.DayOffset)
                .ThenBy(s => s.StartHour)
                .Select(s => new TemplateSlotDto(
                    s.Id,
                    s.TemplateId,
                    s.DayOffset,
                    s.StationId,
                    s.Station?.Name ?? "",
                    s.StartHour,
                    s.ShiftDurationHours,
                    s.LunchAtHour,
                    s.Headcount,
                    s.CreatedAt
                )).ToList()
        );
    }
}
