using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;

namespace TechSupportScheduler.Infrastructure.Services;

public class TemplateSlotService : ITemplateSlotService
{
    private readonly AppDbContext _db;

    public TemplateSlotService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<TemplateSlotDto>> GetByTemplateAsync(long templateId)
    {
        return await _db.TemplateSlots
            .Include(s => s.Station)
            .Where(s => s.TemplateId == templateId)
            .OrderBy(s => s.DayOffset)
            .ThenBy(s => s.StartHour)
            .Select(s => new TemplateSlotDto(
                s.Id,
                s.TemplateId,
                s.DayOffset,
                s.StationId,
                s.Station.Name,
                s.StartHour,
                s.ShiftDurationHours,
                s.LunchAtHour,
                s.Headcount,
                s.CreatedAt
            ))
            .ToListAsync();
    }

    public async Task<TemplateSlotDto?> GetByIdAsync(long templateId, long slotId)
    {
        var slot = await _db.TemplateSlots
            .Include(s => s.Station)
            .FirstOrDefaultAsync(s => s.Id == slotId && s.TemplateId == templateId);

        if (slot is null)
            return null;

        return MapToDto(slot);
    }

    public async Task<TemplateSlotDto> CreateAsync(long templateId, CreateTemplateSlotRequest request)
    {
        await ValidateTemplateExists(templateId);
        await ValidateStationExists(request.StationId);

        var slot = new TemplateSlot
        {
            TemplateId = templateId,
            DayOffset = request.DayOffset,
            StationId = request.StationId,
            StartHour = request.StartHour,
            ShiftDurationHours = request.ShiftDurationHours,
            LunchAtHour = request.LunchAtHour,
            Headcount = request.Headcount,
            CreatedAt = DateTime.UtcNow,
        };

        _db.TemplateSlots.Add(slot);
        await _db.SaveChangesAsync();

        await _db.Entry(slot).Reference(s => s.Station).LoadAsync();
        return MapToDto(slot);
    }

    public async Task<List<TemplateSlotDto>> BulkCreateAsync(long templateId, BulkCreateTemplateSlotsRequest request)
    {
        await ValidateTemplateExists(templateId);

        var stationIds = request.Slots.Select(s => s.StationId).Distinct().ToList();
        var existingStationIds = await _db.Stations
            .Where(s => stationIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToListAsync();

        var missingIds = stationIds.Except(existingStationIds).ToList();
        if (missingIds.Any())
            throw new ArgumentException($"Stations not found: {string.Join(", ", missingIds)}");

        var slots = request.Slots.Select(r => new TemplateSlot
        {
            TemplateId = templateId,
            DayOffset = r.DayOffset,
            StationId = r.StationId,
            StartHour = r.StartHour,
            ShiftDurationHours = r.ShiftDurationHours,
            LunchAtHour = r.LunchAtHour,
            Headcount = r.Headcount,
            CreatedAt = DateTime.UtcNow,
        }).ToList();

        _db.TemplateSlots.AddRange(slots);
        await _db.SaveChangesAsync();

        var slotIds = slots.Select(s => s.Id).ToList();
        var result = await _db.TemplateSlots
            .Include(s => s.Station)
            .Where(s => slotIds.Contains(s.Id))
            .OrderBy(s => s.DayOffset)
            .ThenBy(s => s.StartHour)
            .ToListAsync();

        return result.Select(MapToDto).ToList();
    }

    public async Task<TemplateSlotDto?> UpdateAsync(long templateId, long slotId, UpdateTemplateSlotRequest request)
    {
        var slot = await _db.TemplateSlots
            .FirstOrDefaultAsync(s => s.Id == slotId && s.TemplateId == templateId);

        if (slot is null)
            return null;

        await ValidateStationExists(request.StationId);

        slot.DayOffset = request.DayOffset;
        slot.StationId = request.StationId;
        slot.StartHour = request.StartHour;
        slot.ShiftDurationHours = request.ShiftDurationHours;
        slot.LunchAtHour = request.LunchAtHour;
        slot.Headcount = request.Headcount;

        await _db.SaveChangesAsync();

        await _db.Entry(slot).Reference(s => s.Station).LoadAsync();
        return MapToDto(slot);
    }

    public async Task<bool> DeleteAsync(long templateId, long slotId)
    {
        var slot = await _db.TemplateSlots
            .FirstOrDefaultAsync(s => s.Id == slotId && s.TemplateId == templateId);

        if (slot is null)
            return false;

        _db.TemplateSlots.Remove(slot);
        await _db.SaveChangesAsync();

        return true;
    }

    private async Task ValidateTemplateExists(long templateId)
    {
        var exists = await _db.GoldenTemplates.AnyAsync(t => t.Id == templateId);
        if (!exists)
            throw new ArgumentException($"Template with id {templateId} not found");
    }

    private async Task ValidateStationExists(long stationId)
    {
        var exists = await _db.Stations.AnyAsync(s => s.Id == stationId);
        if (!exists)
            throw new ArgumentException($"Station with id {stationId} not found");
    }

    private static TemplateSlotDto MapToDto(TemplateSlot slot)
    {
        return new TemplateSlotDto(
            slot.Id,
            slot.TemplateId,
            slot.DayOffset,
            slot.StationId,
            slot.Station?.Name ?? "",
            slot.StartHour,
            slot.ShiftDurationHours,
            slot.LunchAtHour,
            slot.Headcount,
            slot.CreatedAt
        );
    }
}
