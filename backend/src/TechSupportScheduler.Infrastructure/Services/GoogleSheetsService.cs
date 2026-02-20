using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Configuration;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Infrastructure.Services;

public class GoogleSheetsService : IGoogleSheetsService
{
    private readonly SheetsService _sheets;
    private readonly string _spreadsheetId;

    private static readonly string[] DayNames =
        { "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота", "Воскресенье" };

    private const int HoursPerDay = 24;
    private const int DaysPerWeek = 7;
    private const int TotalHours = HoursPerDay * DaysPerWeek; // 168
    private const string SheetName = "График пожеланий";

    // Data starts at row 6 (0-indexed: 5), column B (0-indexed: 1)
    private const int DataStartRow = 5;   // 0-indexed row for first employee
    private const int DataStartCol = 1;   // 0-indexed col B
    private const int GapRows = 5;        // empty rows between two tables

    public GoogleSheetsService(IConfiguration configuration)
    {
        _spreadsheetId = configuration["GoogleSheets:SpreadsheetId"]
            ?? throw new InvalidOperationException("GoogleSheets:SpreadsheetId not configured");

        var credPath = configuration["GoogleSheets:CredentialsPath"]
            ?? throw new InvalidOperationException("GoogleSheets:CredentialsPath not configured");

        // Resolve relative to backend root (AppContext.BaseDirectory is bin/Debug/net8.0/)
        var basePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var fullPath = Path.GetFullPath(Path.Combine(basePath, credPath));

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Google credentials file not found: {fullPath}");

        GoogleCredential credential;
        using (var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read))
        {
            credential = GoogleCredential.FromStream(stream)
                .CreateScoped(SheetsService.Scope.Spreadsheets);
        }

        _sheets = new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "TechSupportScheduler",
        });
    }

    public async Task<WishScheduleDto> GetWishScheduleAsync()
    {
        // Read the entire sheet to avoid multiple API calls
        var request = _sheets.Spreadsheets.Values.Get(_spreadsheetId, $"'{SheetName}'");
        request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
        var response = await request.ExecuteAsync();

        var rows = response.Values;
        if (rows == null || rows.Count == 0)
            return new WishScheduleDto { DayNames = DayNames.ToList() };

        // Find employee names in column A starting from DataStartRow
        var employeeNames = new List<string>();
        var table1StartRow = -1;

        // Scan column A from DataStartRow to find employee names (first table)
        for (int r = DataStartRow; r < rows.Count; r++)
        {
            var name = GetCellString(rows[r], 0);
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (table1StartRow == -1) table1StartRow = r;
                employeeNames.Add(name.Trim());
            }
            else if (employeeNames.Count > 0)
            {
                // Hit an empty cell after collecting names — first table ends
                break;
            }
        }

        if (employeeNames.Count == 0)
            return new WishScheduleDto { DayNames = DayNames.ToList() };

        var table1EndRow = table1StartRow + employeeNames.Count; // exclusive

        // Find second table: skip gap rows, then look for the first employee name again
        var table2StartRow = -1;
        var firstName = employeeNames[0];

        for (int r = table1EndRow; r < rows.Count; r++)
        {
            var name = GetCellString(rows[r], 0);
            if (name?.Trim() == firstName)
            {
                table2StartRow = r;
                break;
            }
        }

        // Build result
        var result = new WishScheduleDto
        {
            DayNames = DayNames.ToList(),
            HoursPerDay = HoursPerDay,
        };

        for (int i = 0; i < employeeNames.Count; i++)
        {
            var row = new WishEmployeeRow
            {
                Name = employeeNames[i],
                CanWork = ParseHourRow(rows, table1StartRow + i),
                WantsToWork = table2StartRow >= 0
                    ? ParseHourRow(rows, table2StartRow + i)
                    : new bool[TotalHours],
            };
            result.Employees.Add(row);
        }

        return result;
    }

    private bool[] ParseHourRow(IList<IList<object>> rows, int rowIndex)
    {
        var hours = new bool[TotalHours];
        if (rowIndex < 0 || rowIndex >= rows.Count) return hours;

        var row = rows[rowIndex];
        for (int h = 0; h < TotalHours; h++)
        {
            var colIndex = DataStartCol + h; // B=1, C=2, ...
            var val = GetCellString(row, colIndex);
            hours[h] = !string.IsNullOrWhiteSpace(val);
        }

        return hours;
    }

    private static string? GetCellString(IList<object> row, int colIndex)
    {
        if (colIndex >= row.Count) return null;
        return row[colIndex]?.ToString();
    }

    private const string VacationSheetName = "Отпуска 2026";
    private const int VacationYear = 2026;
    private const int VacDataStartRow = 5;  // 0-indexed row 5 = sheet row 6
    private const int VacDataStartCol = 3;  // col D (col0=name, col1=status, col2=count, col3+=days)

    // Days per month in 2026 (non-leap year)
    private static readonly int[] DaysInMonth2026 =
        { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    public async Task<VacationScheduleDto> GetVacationsAsync()
    {
        var request = _sheets.Spreadsheets.Values.Get(_spreadsheetId, $"'{VacationSheetName}'");
        request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
        var response = await request.ExecuteAsync();

        var rows = response.Values;
        if (rows == null || rows.Count == 0)
            return new VacationScheduleDto { Year = VacationYear };

        // Build column-to-date mapping: col3 = Jan 1, col4 = Jan 2, ...
        var colToDate = new Dictionary<int, DateOnly>();
        int col = VacDataStartCol;
        for (int month = 1; month <= 12; month++)
        {
            int days = DaysInMonth2026[month - 1];
            for (int day = 1; day <= days; day++)
            {
                colToDate[col] = new DateOnly(VacationYear, month, day);
                col++;
            }
        }

        var result = new VacationScheduleDto { Year = VacationYear };

        // Scan employees from VacDataStartRow, skip empty/header rows
        for (int r = VacDataStartRow; r < rows.Count; r++)
        {
            var name = GetCellString(rows[r], 0)?.Trim();
            if (string.IsNullOrWhiteSpace(name)) continue;

            // Skip known headers/separators
            if (name.StartsWith("2") && name.Contains("линия")) continue; // "2ая линия"
            if (name.ToLower() == "vacancy") continue;

            var empRow = new VacationEmployeeRow { Name = name };
            foreach (var kvp in colToDate)
            {
                var val = GetCellString(rows[r], kvp.Key);
                if (!string.IsNullOrWhiteSpace(val))
                {
                    empRow.VacationDates.Add(kvp.Value.ToString("yyyy-MM-dd"));
                }
            }
            result.Employees.Add(empRow);
        }

        return result;
    }

    private const string SkeletonSheetName = "Скелет-шаблон";
    private const int SkelDataStartRow = 3;  // 0-indexed row 3 = sheet row 4 (first employee)
    private const int SkelDataStartCol = 1;  // col B = hour 0
    private const int SkelWeekCount = 6;
    private static readonly HashSet<string> ValidShiftSymbols = new(StringComparer.OrdinalIgnoreCase) { "ч", "1", "с", "у" };

    public async Task<SkeletonTemplateDto> GetSkeletonTemplateAsync()
    {
        var request = _sheets.Spreadsheets.Values.Get(_spreadsheetId, $"'{SkeletonSheetName}'");
        request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
        var response = await request.ExecuteAsync();

        var rows = response.Values;
        if (rows == null || rows.Count == 0)
            return new SkeletonTemplateDto();

        // Find week boundaries: scan column A for groups of names separated by empty rows
        var weekStarts = new List<int>();
        var weekLengths = new List<int>();
        bool inWeek = false;
        int currentStart = 0;
        int currentCount = 0;

        for (int r = SkelDataStartRow; r < rows.Count; r++)
        {
            var name = GetCellString(rows[r], 0)?.Trim();
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (!inWeek)
                {
                    currentStart = r;
                    currentCount = 0;
                    inWeek = true;
                }
                currentCount++;
            }
            else if (inWeek)
            {
                weekStarts.Add(currentStart);
                weekLengths.Add(currentCount);
                inWeek = false;
                if (weekStarts.Count >= SkelWeekCount) break;
            }
        }
        // Handle last week if sheet doesn't end with empty row
        if (inWeek && weekStarts.Count < SkelWeekCount)
        {
            weekStarts.Add(currentStart);
            weekLengths.Add(currentCount);
        }

        var result = new SkeletonTemplateDto
        {
            EmployeesPerWeek = weekLengths.Count > 0 ? weekLengths[0] : 0,
        };

        for (int w = 0; w < Math.Min(SkelWeekCount, weekStarts.Count); w++)
        {
            var week = new SkeletonWeek { WeekIndex = w };
            var start = weekStarts[w];
            var count = weekLengths[w];

            for (int i = 0; i < count; i++)
            {
                var shiftRow = new SkeletonShiftRow();
                var row = rows[start + i];

                for (int h = 0; h < TotalHours; h++)
                {
                    var val = GetCellString(row, SkelDataStartCol + h)?.Trim().ToLower();
                    if (!string.IsNullOrWhiteSpace(val) && ValidShiftSymbols.Contains(val))
                    {
                        shiftRow.Cells[h] = val;
                    }
                }
                week.Rows.Add(shiftRow);
            }
            result.Weeks.Add(week);
        }

        return result;
    }

    private const string ExportTemplateSheetName = "Шаблон отладки";
    private const int ExportDataStartRow = 7;  // 0-indexed row 7 = sheet row 8 (first employee)
    private const int ExportDataStartCol = 2;  // col C = hour 0
    private const int ExportWeekCount = 6;

    public async Task<ExportScheduleResponse> ExportScheduleAsync(ExportScheduleRequest request)
    {
        if (request.Weeks.Count != ExportWeekCount)
            throw new ArgumentException($"Expected {ExportWeekCount} weeks, got {request.Weeks.Count}");

        int targetMonth = request.Month + 1; // 0-based from frontend to 1-based

        // ── Compute week date ranges (Mon of each week) ──
        var firstDay = new DateOnly(request.Year, targetMonth, 1);
        var dow = ((int)firstDay.DayOfWeek + 6) % 7; // 0=Mon
        var monday = firstDay.AddDays(-dow);
        var weekMondays = new DateOnly[ExportWeekCount];
        for (int i = 0; i < ExportWeekCount; i++)
            weekMondays[i] = monday.AddDays(i * 7);

        // ── Build lookup: employeeName -> per-week cells ──
        var empLookup = new Dictionary<string, Dictionary<int, string?[]>>(StringComparer.OrdinalIgnoreCase);
        for (int w = 0; w < request.Weeks.Count; w++)
        {
            foreach (var row in request.Weeks[w].Rows)
            {
                if (!empLookup.TryGetValue(row.EmployeeName, out var weekMap))
                {
                    weekMap = new Dictionary<int, string?[]>();
                    empLookup[row.EmployeeName] = weekMap;
                }
                weekMap[w] = row.Cells;
            }
        }

        // 1. Find and duplicate the template sheet
        var spreadsheet = await _sheets.Spreadsheets.Get(_spreadsheetId).ExecuteAsync();
        var sourceSheet = spreadsheet.Sheets.FirstOrDefault(s => s.Properties.Title == ExportTemplateSheetName)
            ?? throw new InvalidOperationException($"Sheet '{ExportTemplateSheetName}' not found");
        var sourceSheetId = sourceSheet.Properties.SheetId!.Value;

        var monthNames = new[] { "", "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь",
            "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь" };
        var newSheetName = $"{monthNames[targetMonth]} {request.Year}";
        if (spreadsheet.Sheets.Any(s => s.Properties.Title == newSheetName))
            newSheetName += $" ({DateTime.Now:HH:mm})";

        await _sheets.Spreadsheets.BatchUpdate(new BatchUpdateSpreadsheetRequest
        {
            Requests = new List<Request>
            {
                new Request { DuplicateSheet = new DuplicateSheetRequest
                    { SourceSheetId = sourceSheetId, NewSheetName = newSheetName } }
            }
        }, _spreadsheetId).ExecuteAsync();

        // 2. Read the copied sheet to find week blocks with employee names
        var readReq = _sheets.Spreadsheets.Values.Get(_spreadsheetId, $"'{newSheetName}'");
        readReq.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
        var sheetRows = (await readReq.ExecuteAsync()).Values;

        // Parse week blocks: list of (sheetRow0idx, empName) per week
        var weekBlocks = new List<List<(int row, string name)>>();
        var curBlock = new List<(int row, string name)>();

        for (int r = ExportDataStartRow; r < sheetRows.Count; r++)
        {
            var cellName = GetCellString(sheetRows[r], 0)?.Trim();
            bool isEmpRow = !string.IsNullOrWhiteSpace(cellName) && !cellName.StartsWith("Часы за");
            if (isEmpRow)
            {
                curBlock.Add((r, cellName!));
            }
            else if (curBlock.Count > 0)
            {
                weekBlocks.Add(curBlock);
                curBlock = new List<(int row, string name)>();
                if (weekBlocks.Count >= ExportWeekCount) break;
            }
        }
        if (curBlock.Count > 0 && weekBlocks.Count < ExportWeekCount)
            weekBlocks.Add(curBlock);

        // 3. Build value ranges — match by name, filter out days outside month
        var valueRanges = new List<ValueRange>();
        int matched = 0, skipped = 0;

        for (int w = 0; w < Math.Min(ExportWeekCount, weekBlocks.Count); w++)
        {
            var wMon = weekMondays[w];

            foreach (var (sheetRow, templateName) in weekBlocks[w])
            {
                // Find matching employee data by name
                string?[]? cells = null;
                if (empLookup.TryGetValue(templateName, out var weekMap))
                    weekMap.TryGetValue(w, out cells);

                if (cells == null) { skipped++; continue; }

                // Build 168-cell row, blanking out hours outside target month
                var rowValues = new List<object>();
                for (int d = 0; d < DaysPerWeek; d++)
                {
                    var date = wMon.AddDays(d);
                    bool inMonth = date.Year == request.Year && date.Month == targetMonth;
                    for (int h = 0; h < HoursPerDay; h++)
                    {
                        int idx = d * HoursPerDay + h;
                        if (inMonth && idx < cells.Length && cells[idx] != null)
                            rowValues.Add(cells[idx]!);
                        else
                            rowValues.Add("");
                    }
                }

                var range = $"'{newSheetName}'!C{sheetRow + 1}";
                valueRanges.Add(new ValueRange
                {
                    Range = range,
                    Values = new List<IList<object>> { rowValues },
                    MajorDimension = "ROWS",
                });
                matched++;
            }
        }

        if (valueRanges.Count > 0)
        {
            await _sheets.Spreadsheets.Values.BatchUpdate(new BatchUpdateValuesRequest
            {
                ValueInputOption = "USER_ENTERED",
                Data = valueRanges,
            }, _spreadsheetId).ExecuteAsync();
        }

        return new ExportScheduleResponse
        {
            SheetName = newSheetName,
            Message = $"Экспортировано в '{newSheetName}': {matched} сотрудников × {weekBlocks.Count} недель"
                + (skipped > 0 ? $", пропущено {skipped} (не найден в результатах солвера)" : ""),
        };
    }

    public async Task<object> DebugSheetAsync(string sheetName, int startRow, int endRow, int startCol, int endCol)
    {
        var request = _sheets.Spreadsheets.Values.Get(_spreadsheetId, $"'{sheetName}'");
        request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
        var response = await request.ExecuteAsync();
        var rows = response.Values;
        if (rows == null) return new { totalRows = 0, data = Array.Empty<object>() };

        var result = new List<object>();
        for (int r = startRow; r <= Math.Min(endRow, rows.Count - 1); r++)
        {
            var row = rows[r];
            var cells = new Dictionary<string, string?>();
            cells["_row"] = (r + 1).ToString();
            cells["_colCount"] = row.Count.ToString();
            for (int c = startCol; c <= Math.Min(endCol, row.Count - 1); c++)
            {
                cells[$"col{c}"] = row[c]?.ToString();
            }
            result.Add(cells);
        }
        return new { totalRows = rows.Count, data = result };
    }

    public async Task<object> DebugRawDataAsync(int startRow, int endRow, int startCol, int endCol)
    {
        var request = _sheets.Spreadsheets.Values.Get(_spreadsheetId, $"'{SheetName}'");
        request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.FORMATTEDVALUE;
        var response = await request.ExecuteAsync();
        var rows = response.Values;

        var result = new List<object>();
        for (int r = startRow; r <= Math.Min(endRow, rows.Count - 1); r++)
        {
            var row = rows[r];
            var cells = new Dictionary<string, string?>();
            cells["_row"] = (r + 1).ToString(); // 1-indexed for readability
            cells["_colCount"] = row.Count.ToString();
            for (int c = startCol; c <= Math.Min(endCol, row.Count - 1); c++)
            {
                cells[$"col{c}"] = row[c]?.ToString();
            }
            result.Add(cells);
        }
        return new { totalRows = rows.Count, data = result };
    }
}
