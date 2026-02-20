using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;

namespace TechSupportScheduler.Infrastructure.Services;

public class StationService : IStationService
{
    private readonly AppDbContext _db;

    public StationService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<StationListDto>> GetAllAsync()
    {
        return await _db.Stations
            .OrderBy(s => s.Name)
            .Select(s => new StationListDto(
                s.Id,
                s.Name,
                s.StationType.ToString(),
                s.StartType.ToString(),
                s.Description,
                s.CreatedAt
            ))
            .ToListAsync();
    }

    public async Task<StationDetailDto?> GetByIdAsync(long id)
    {
        var station = await _db.Stations
            .Include(s => s.TemplateSlots)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (station is null)
            return null;

        return MapToDetailDto(station);
    }

    public async Task<StationDetailDto> CreateAsync(CreateStationRequest request)
    {
        if (!Enum.TryParse<StationType>(request.StationType, true, out var stationType))
            throw new ArgumentException($"Invalid StationType: {request.StationType}");

        if (!Enum.TryParse<StartType>(request.StartType, true, out var startType))
            throw new ArgumentException($"Invalid StartType: {request.StartType}");

        var station = new Station
        {
            Name = request.Name,
            StationType = stationType,
            StartType = startType,
            AllowedStartHoursJson = request.AllowedStartHours != null
                ? JsonSerializer.Serialize(request.AllowedStartHours)
                : null,
            Description = request.Description,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.Stations.Add(station);
        await _db.SaveChangesAsync();

        return MapToDetailDto(station);
    }

    public async Task<StationDetailDto?> UpdateAsync(long id, UpdateStationRequest request)
    {
        var station = await _db.Stations
            .Include(s => s.TemplateSlots)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (station is null)
            return null;

        if (!Enum.TryParse<StationType>(request.StationType, true, out var stationType))
            throw new ArgumentException($"Invalid StationType: {request.StationType}");

        if (!Enum.TryParse<StartType>(request.StartType, true, out var startType))
            throw new ArgumentException($"Invalid StartType: {request.StartType}");

        station.Name = request.Name;
        station.StationType = stationType;
        station.StartType = startType;
        station.AllowedStartHoursJson = request.AllowedStartHours != null
            ? JsonSerializer.Serialize(request.AllowedStartHours)
            : null;
        station.Description = request.Description;
        station.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapToDetailDto(station);
    }

    public async Task<bool> DeleteAsync(long id)
    {
        var station = await _db.Stations
            .Include(s => s.TemplateSlots)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (station is null)
            return false;

        if (station.TemplateSlots.Any())
            throw new InvalidOperationException(
                "Cannot delete station that is referenced by template slots.");

        _db.Stations.Remove(station);
        await _db.SaveChangesAsync();

        return true;
    }

    private static StationDetailDto MapToDetailDto(Station station)
    {
        List<byte>? allowedHours = null;
        if (!string.IsNullOrEmpty(station.AllowedStartHoursJson))
        {
            allowedHours = JsonSerializer.Deserialize<List<byte>>(station.AllowedStartHoursJson);
        }

        return new StationDetailDto(
            station.Id,
            station.Name,
            station.StationType.ToString(),
            station.StartType.ToString(),
            allowedHours,
            station.Description,
            station.CreatedAt,
            station.UpdatedAt,
            station.TemplateSlots.Count
        );
    }
}
