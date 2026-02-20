namespace TechSupportScheduler.Core.DTOs;

public class WishScheduleDto
{
    public List<WishEmployeeRow> Employees { get; set; } = new();
    public List<string> DayNames { get; set; } = new();
    public int HoursPerDay { get; set; } = 24;
}

public class WishEmployeeRow
{
    public string Name { get; set; } = string.Empty;
    // 7 days × 24 hours = 168 booleans — can work (capability map)
    public bool[] CanWork { get; set; } = Array.Empty<bool>();
    // 7 days × 24 hours = 168 booleans — wants to work (ideal schedule)
    public bool[] WantsToWork { get; set; } = Array.Empty<bool>();
}
