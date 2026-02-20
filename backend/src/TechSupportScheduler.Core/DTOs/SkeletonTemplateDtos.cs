namespace TechSupportScheduler.Core.DTOs;

public class SkeletonTemplateDto
{
    public List<SkeletonWeek> Weeks { get; set; } = new();
    public int EmployeesPerWeek { get; set; }
}

public class SkeletonWeek
{
    public int WeekIndex { get; set; } // 0-5
    public List<SkeletonShiftRow> Rows { get; set; } = new();
}

public class SkeletonShiftRow
{
    // 168 cells (7 days × 24 hours), null = empty, otherwise "ч","1","с","у"
    public string?[] Cells { get; set; } = new string?[168];
}
