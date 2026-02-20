namespace TechSupportScheduler.Core.DTOs;

public class VacationScheduleDto
{
    public List<VacationEmployeeRow> Employees { get; set; } = new();
    public int Year { get; set; } = 2026;
}

public class VacationEmployeeRow
{
    public string Name { get; set; } = string.Empty;
    public List<string> VacationDates { get; set; } = new(); // ISO "2026-01-15"
}
