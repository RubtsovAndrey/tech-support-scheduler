namespace TechSupportScheduler.Core.DTOs;

public class ExportScheduleRequest
{
    public int Year { get; set; }
    /// <summary>0-based month (0=Jan..11=Dec), same as frontend convention.</summary>
    public int Month { get; set; }
    /// <summary>6 weeks, each containing rows per employee. Each row has 168 cells (string? — "ч","1","с","у" or null).</summary>
    public List<ExportWeek> Weeks { get; set; } = new();
}

public class ExportWeek
{
    public List<ExportEmployeeRow> Rows { get; set; } = new();
}

public class ExportEmployeeRow
{
    public string EmployeeName { get; set; } = string.Empty;
    /// <summary>168 cells: 7 days × 24 hours. null = empty, otherwise shift symbol.</summary>
    public string?[] Cells { get; set; } = new string?[168];
}

public class ExportScheduleResponse
{
    public string SheetName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
