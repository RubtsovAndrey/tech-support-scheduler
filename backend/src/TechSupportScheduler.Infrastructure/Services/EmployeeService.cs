using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;

namespace TechSupportScheduler.Infrastructure.Services;

public class EmployeeService : IEmployeeService
{
    private readonly AppDbContext _db;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public EmployeeService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<EmployeeListDto>> GetAllAsync(bool activeOnly = true)
    {
        var query = _db.Employees.AsQueryable();

        if (activeOnly)
            query = query.Where(e => e.IsActive);

        var employees = await query
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.LastName)
            .ThenBy(e => e.FirstName)
            .ToListAsync();

        return employees.Select(e => new EmployeeListDto(
            e.Id,
            e.FirstName,
            e.LastName,
            ParseList(e.AllowedRolesJson),
            ParseList(e.BrigadesJson),
            e.SortOrder,
            e.TargetDaysPerWeek,
            e.MaxConsecutiveDays,
            e.HasCustomShifts,
            e.IsActive,
            e.CreatedAt
        )).ToList();
    }

    public async Task<EmployeeDetailDto?> GetByIdAsync(long id)
    {
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == id);
        return employee is null ? null : MapToDetailDto(employee);
    }

    public async Task<EmployeeDetailDto> CreateAsync(CreateEmployeeRequest request)
    {
        var employee = new Employee
        {
            FirstName = request.FirstName,
            LastName = request.LastName,
            AllowedRolesJson = SerializeList(request.AllowedRoles),
            BrigadesJson = SerializeList(request.Brigades),
            TargetDaysPerWeek = request.TargetDaysPerWeek,
            MaxConsecutiveDays = request.MaxConsecutiveDays,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.Employees.Add(employee);
        await _db.SaveChangesAsync();

        return MapToDetailDto(employee);
    }

    public async Task<EmployeeDetailDto?> UpdateAsync(long id, UpdateEmployeeRequest request)
    {
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == id);
        if (employee is null)
            return null;

        employee.FirstName = request.FirstName;
        employee.LastName = request.LastName;
        employee.AllowedRolesJson = SerializeList(request.AllowedRoles);
        employee.BrigadesJson = SerializeList(request.Brigades);
        employee.TargetDaysPerWeek = request.TargetDaysPerWeek;
        employee.MaxConsecutiveDays = request.MaxConsecutiveDays;
        employee.HasCustomShifts = request.HasCustomShifts;
        employee.IsActive = request.IsActive;
        employee.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapToDetailDto(employee);
    }

    public async Task<bool> ArchiveAsync(long id)
    {
        var employee = await _db.Employees.FindAsync(id);
        if (employee is null) return false;

        employee.IsActive = false;
        employee.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RestoreAsync(long id)
    {
        var employee = await _db.Employees.FindAsync(id);
        if (employee is null) return false;

        employee.IsActive = true;
        employee.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(long id)
    {
        var employee = await _db.Employees.FindAsync(id);
        if (employee is null) return false;
        if (employee.IsActive)
            throw new InvalidOperationException("Cannot delete an active employee. Archive first.");

        _db.Employees.Remove(employee);
        await _db.SaveChangesAsync();
        return true;
    }

    private static readonly HashSet<string> SyncSkipNames = new(StringComparer.OrdinalIgnoreCase)
        { "vacancy", "new_employee", "2ая линия" };

    private static bool IsValidEmployeeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (SyncSkipNames.Contains(name)) return false;
        if (!name.Contains(' ')) return false; // real names have first + last
        return true;
    }

    public async Task<SyncEmployeesResponse> SyncFromNamesAsync(List<string> fullNames)
    {
        var allEmployees = await _db.Employees.ToListAsync();
        var existingMap = allEmployees
            .GroupBy(e => $"{e.FirstName} {e.LastName}", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var created = new List<string>();
        int sortIndex = 0;

        for (int i = 0; i < fullNames.Count; i++)
        {
            var name = fullNames[i].Trim();
            if (!IsValidEmployeeName(name)) continue;
            if (existingMap.TryGetValue(name, out var emp))
            {
                emp.SortOrder = sortIndex;
                emp.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                var parts = name.Split(' ', 2);
                var newEmp = new Employee
                {
                    FirstName = parts[0],
                    LastName = parts.Length > 1 ? parts[1] : "",
                    SortOrder = sortIndex,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                _db.Employees.Add(newEmp);
                existingMap[name] = newEmp;
                created.Add(name);
            }
            sortIndex++;
        }

        await _db.SaveChangesAsync();

        return new SyncEmployeesResponse(
            Created: created.Count,
            AlreadyExist: fullNames.Count - created.Count,
            CreatedNames: created
        );
    }

    private static EmployeeDetailDto MapToDetailDto(Employee e)
    {
        return new EmployeeDetailDto(
            e.Id, e.FirstName, e.LastName,
            ParseList(e.AllowedRolesJson),
            ParseList(e.BrigadesJson),
            e.SortOrder,
            e.TargetDaysPerWeek, e.MaxConsecutiveDays,
            e.HasCustomShifts,
            e.IsActive, e.CreatedAt, e.UpdatedAt
        );
    }

    private static List<string> ParseList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try { return JsonSerializer.Deserialize<List<string>>(json, JsonOpts) ?? new List<string>(); }
        catch { return new List<string>(); }
    }

    private static string? SerializeList(List<string>? items)
    {
        if (items is null || items.Count == 0) return null;
        return JsonSerializer.Serialize(items, JsonOpts);
    }
}
