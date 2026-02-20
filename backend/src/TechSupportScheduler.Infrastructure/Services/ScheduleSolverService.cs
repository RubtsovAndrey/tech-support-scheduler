using System.Diagnostics;
using Google.OrTools.Sat;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace TechSupportScheduler.Infrastructure.Services;

public class ScheduleSolverService : ISolverService
{
    private readonly IGoogleSheetsService _sheets;
    private readonly AppDbContext _db;

    private const int HoursPerDay = 24;
    private const int DaysPerWeek = 7;
    private const int HoursPerWeek = HoursPerDay * DaysPerWeek; // 168
    private const int WeeksCount = 6;

    // Penalty weights
    private const int WhitePenalty = 3;    // work in white cell (can't & doesn't want)
    private const int BluePenalty = 1;     // work in blue cell (can but doesn't want)
    private const int UnfilledPenalty = 100; // per unfilled shift
    private const int TargetDeviationPenalty = 50; // per day off from target (> WhitePenalty×10=30, < UnfilledPenalty=100)
    private const int FairnessWeight = 2;  // weight for max-employee-penalty term
    private const int MinRestGap = 10;     // absStart(s2) - absEnd(s1) must be >= 10 → 9 empty cells between shifts
    private const int RoleDiversityPenalty = 10;  // per shift imbalance (max−min) per week for multi-role employees
    private const int RoleMonthDiversityPenalty = 3; // per shift imbalance across full-month weeks for 3+ role employees

    public ScheduleSolverService(IGoogleSheetsService sheets, AppDbContext db)
    {
        _sheets = sheets;
        _db = db;
    }

    public async Task<SolverResultDto> RunAsync(int year, int month)
    {
        var sw = Stopwatch.StartNew();
        var logs = new List<SolverLogEntryDto>();

        logs.Add(Info("Init", $"Starting solver for {year}-{month + 1:D2}"));

        // ── 1. Load all data ──
        var skeleton = await _sheets.GetSkeletonTemplateAsync();
        var wishes = await _sheets.GetWishScheduleAsync();
        var vacations = await _sheets.GetVacationsAsync();
        var dbEmployees = await _db.Employees
            .Where(e => e.IsActive)
            .OrderBy(e => e.SortOrder)
            .ToListAsync();
        var weeklyConstraints = await _db.WeeklyHourConstraints.ToListAsync();

        logs.Add(Info("Data", $"Loaded: {dbEmployees.Count} employees, {skeleton.Weeks.Count} weeks, " +
                               $"{wishes.Employees.Count} wish rows, {weeklyConstraints.Count} constraints"));

        // ── 2. Compute date ranges for the 6 weeks ──
        var weekDateRanges = ComputeWeekDateRanges(year, month);

        // ── 3. Parse skeleton into individual shifts ──
        var shifts = ParseSkeleton(skeleton);
        logs.Add(Info("Parse", $"Extracted {shifts.Count} shifts from skeleton"));

        // ── 4. Build solver employees ──
        var employees = BuildSolverEmployees(dbEmployees, wishes, weeklyConstraints, vacations);
        logs.Add(Info("Employees", $"Built {employees.Count} solver employees"));

        // Log shift parsing details
        int linked = shifts.Count(s => s.LinkedShiftId.HasValue);
        int edgeRem = shifts.Count(s => s.IsEdgeRemainder);
        int crossWeekCont = shifts.Count(s => s.IsCrossWeekContinuation);
        int tenHour = shifts.Count(s => s.Hours.Count == 10);
        logs.Add(Info("Parse", $"Shifts: {shifts.Count} total, {tenHour} 10h, {linked} linked, {edgeRem} edge, {crossWeekCont} continuations"));

        // Brigade breakdown for week 1 (diagnostic)
        var week1Shifts = shifts.Where(s => s.WeekIndex == 1 && s.Hours.Count == 10).ToList();
        var brigadeByDay = week1Shifts.GroupBy(s => (s.Brigade ?? "null", s.DayOfWeek))
            .OrderBy(g => g.Key.DayOfWeek).ThenBy(g => g.Key.Item1);
        var brigSummary = string.Join(", ", brigadeByDay.Select(g => $"d{g.Key.DayOfWeek}:{g.Key.Item1}={g.Count()}"));
        logs.Add(Info("Parse", $"Week1 brigade breakdown (10h): {brigSummary}"));

        // Log RequiredHours per employee
        foreach (var emp in employees)
        {
            int totalReq = emp.RequiredHoursPerWeek.Values.Sum(s => s.Count);
            int totalBlk = emp.BlockedHoursPerWeek.Values.Sum(s => s.Count);
            if (totalReq > 0 || emp.HasCustomShifts)
                logs.Add(Info("Employee", $"{emp.Name}: Required={emp.AllRequiredHours.Count}h/week ({totalReq} total), Blocked={totalBlk} total, " +
                    $"Brigades=[{string.Join(",", emp.Brigades)}], CustomShifts={emp.HasCustomShifts}"));
        }

        // Log blue-exempt employees
        foreach (var emp in employees)
        {
            int wantHours = emp.WantsToWork.Count(w => w);
            int needHours = emp.HasCustomShifts ? 0 : emp.TargetDaysPerWeek * 10;
            if (wantHours < needHours)
                logs.Add(Info("BlueExempt", $"{emp.Name}: wantsToWork={wantHours}h < target={needHours}h → blue penalty exempt"));
        }

        // ── 5. Build compatibility matrix ──
        var compatible = BuildCompatibilityMatrix(employees, shifts, weekDateRanges, logs);

        // ── 6. Handle Required constraints (pre-assignments) ──
        var preAssignments = FindPreAssignments(employees, shifts, compatible, logs);
        logs.Add(Info("PreAssign", $"Total pre-assignments: {preAssignments.Count}"));

        // ── 7. Run CP-SAT solver (with fallback if infeasible) ──
        var (assignments, unfilled) = await SolveCpSat(employees, shifts, compatible, preAssignments, weekDateRanges, logs);

        // If infeasible with pre-assignments, retry without them
        if (assignments.Count == 0 && preAssignments.Count > 0)
        {
            logs.Add(Warn("Fallback", "Model infeasible with pre-assignments. Retrying without hard pre-assignments..."));
            (assignments, unfilled) = await SolveCpSat(employees, shifts, compatible,
                new Dictionary<int, int>(), weekDateRanges, logs);
        }

        // If still infeasible, retry without MaxConsecutiveDays
        if (assignments.Count == 0)
        {
            logs.Add(Warn("Fallback", "Still infeasible. Retrying without MaxConsecutiveDays constraint..."));
            (assignments, unfilled) = await SolveCpSatRelaxed(employees, shifts, compatible, weekDateRanges, logs);
        }

        sw.Stop();

        // ── 8. Build result ──
        var result = BuildResult(employees, shifts, assignments, unfilled, skeleton, logs, sw.ElapsedMilliseconds, weekDateRanges, year, month);

        return result;
    }

    // ════════════════════════════════════════════════════════════════
    // Date ranges
    // ════════════════════════════════════════════════════════════════

    private List<(DateOnly start, DateOnly end)> ComputeWeekDateRanges(int year, int month)
    {
        var firstDay = new DateOnly(year, month + 1, 1); // month is 0-based from frontend
        // Find Monday of the week containing the 1st
        var dayOfWeek = ((int)firstDay.DayOfWeek + 6) % 7; // 0=Mon
        var monday = firstDay.AddDays(-dayOfWeek);

        var ranges = new List<(DateOnly start, DateOnly end)>();
        for (int i = 0; i < WeeksCount; i++)
        {
            var start = monday.AddDays(i * 7);
            var end = start.AddDays(6);
            ranges.Add((start, end));
        }
        return ranges;
    }

    // ════════════════════════════════════════════════════════════════
    // Skeleton parser: extract individual shifts
    // ════════════════════════════════════════════════════════════════

    private List<SolverShift> ParseSkeleton(SkeletonTemplateDto skeleton)
    {
        var shifts = new List<SolverShift>();
        int id = 0;

        for (int wi = 0; wi < skeleton.Weeks.Count && wi < WeeksCount; wi++)
        {
            var week = skeleton.Weeks[wi];
            for (int ri = 0; ri < week.Rows.Count; ri++)
            {
                var row = week.Rows[ri];
                int cellCount = DaysPerWeek * HoursPerDay; // 168
                int pos = 0;

                while (pos < cellCount)
                {
                    // Skip empty cells
                    if (row.Cells[pos] == null) { pos++; continue; }

                    // Collect contiguous non-null cells into one shift
                    var hours = new List<ShiftHour>();
                    var coveredDays = new HashSet<int>();

                    while (pos < cellCount && row.Cells[pos] != null)
                    {
                        int d = pos / HoursPerDay;
                        int h = pos % HoursPerDay;
                        coveredDays.Add(d);
                        hours.Add(new ShiftHour { Hour = h, Symbol = row.Cells[pos]!, DayOfWeek = d });
                        pos++;
                    }

                    if (hours.Count == 0) continue;

                    int startDay = hours[0].DayOfWeek;

                    // Infer brigade from hour range + symbols
                    string? brigade = InferBrigade(hours);

                    var shift = new SolverShift
                    {
                        Id = id++,
                        WeekIndex = wi,
                        DayOfWeek = startDay,
                        OriginalRowIndex = ri,
                        Hours = hours,
                        CoveredDays = coveredDays.OrderBy(x => x).ToList(),
                        RequiresChat = hours.Any(h => h.Symbol == "ч"),
                        RequiresCalls = hours.Any(h => h.Symbol == "1"),
                        RequiresService = hours.Any(h => h.Symbol is "с" or "у"),
                        Brigade = brigade,
                    };
                    shifts.Add(shift);
                }
            }
        }

        // ── Mark edge remainders ──
        // First week: blocks starting at Monday hour 0 are remainders from before the schedule
        foreach (var s in shifts.Where(s => s.WeekIndex == 0 && s.DayOfWeek == 0 && s.Hours[0].Hour == 0))
            s.IsEdgeRemainder = true;
        // Last week: blocks ending at Sunday hour 23 are starts of shifts continuing beyond
        int lastWeek = Math.Min(skeleton.Weeks.Count, WeeksCount) - 1;
        foreach (var s in shifts.Where(s => s.WeekIndex == lastWeek && s.Hours.Last().DayOfWeek == 6 && s.Hours.Last().Hour == 23))
            s.IsEdgeRemainder = true;

        // ── Cross-week linking ──
        // Sunday evening shifts (ending at hour 23, day 6) in week N
        // should link to Monday morning shifts (starting at hour 0, day 0) in week N+1
        // on the same OriginalRowIndex
        for (int wi = 0; wi < Math.Min(skeleton.Weeks.Count, WeeksCount) - 1; wi++)
        {
            var sundayShifts = shifts.Where(s => s.WeekIndex == wi &&
                s.Hours.Last().DayOfWeek == 6 && s.Hours.Last().Hour == 23).ToList();

            foreach (var sunShift in sundayShifts)
            {
                var monShift = shifts.FirstOrDefault(s => s.WeekIndex == wi + 1 &&
                    s.OriginalRowIndex == sunShift.OriginalRowIndex &&
                    s.DayOfWeek == 0 && s.Hours[0].Hour == 0);

                if (monShift != null)
                {
                    sunShift.LinkedShiftId = monShift.Id;
                    monShift.LinkedShiftId = sunShift.Id;
                    monShift.IsCrossWeekContinuation = true;
                }
            }
        }

        return shifts;
    }

    // ════════════════════════════════════════════════════════════════
    // Build solver employees
    // ════════════════════════════════════════════════════════════════

    private List<SolverEmployee> BuildSolverEmployees(
        List<Employee> dbEmployees,
        WishScheduleDto wishes,
        List<WeeklyHourConstraint> constraints,
        VacationScheduleDto vacations)
    {
        var wishMap = wishes.Employees.ToDictionary(w => w.Name, w => w);
        var vacMap = vacations.Employees.ToDictionary(v => v.Name, v => v);

        var result = new List<SolverEmployee>();

        foreach (var emp in dbEmployees)
        {
            var name = $"{emp.FirstName} {emp.LastName}";
            var roles = emp.AllowedRolesJson != null
                ? System.Text.Json.JsonSerializer.Deserialize<List<string>>(emp.AllowedRolesJson) ?? new()
                : new List<string>();
            var brigades = emp.BrigadesJson != null
                ? System.Text.Json.JsonSerializer.Deserialize<List<string>>(emp.BrigadesJson) ?? new()
                : new List<string>();

            var canChat = roles.Contains("Chat");
            var canCalls = roles.Contains("Calls");
            var canService = brigades.Count > 0;

            var se = new SolverEmployee
            {
                Id = emp.Id,
                Name = name,
                CanChat = canChat,
                CanCalls = canCalls,
                CanService = canService,
                Brigades = brigades,
                TargetDaysPerWeek = emp.TargetDaysPerWeek,
                MaxConsecutiveDays = emp.MaxConsecutiveDays,
                HasCustomShifts = emp.HasCustomShifts,
            };

            // Wish schedule
            if (wishMap.TryGetValue(name, out var wish))
            {
                se.CanWork = wish.CanWork;
                se.WantsToWork = wish.WantsToWork;
            }

            // Constraints (per-week)
            var empConstraints = constraints.Where(c => c.EmployeeId == emp.Id);
            foreach (var c in empConstraints)
            {
                int wi = c.WeekIndex;
                var pair = ((int)c.DayOfWeek, (int)c.Hour);
                if (c.ConstraintType == ConstraintType.Required)
                {
                    if (!se.RequiredHoursPerWeek.ContainsKey(wi))
                        se.RequiredHoursPerWeek[wi] = new HashSet<(int, int)>();
                    se.RequiredHoursPerWeek[wi].Add(pair);
                    se.AllRequiredHours.Add(pair);
                }
                else
                {
                    if (!se.BlockedHoursPerWeek.ContainsKey(wi))
                        se.BlockedHoursPerWeek[wi] = new HashSet<(int, int)>();
                    se.BlockedHoursPerWeek[wi].Add(pair);
                    se.AllBlockedHours.Add(pair);
                }
            }

            // Vacations
            if (vacMap.TryGetValue(name, out var vac))
            {
                foreach (var dateStr in vac.VacationDates)
                {
                    if (DateOnly.TryParse(dateStr, out var d))
                        se.VacationDates.Add(d);
                }
            }

            result.Add(se);
        }

        return result;
    }

    // ════════════════════════════════════════════════════════════════
    // Compatibility matrix
    // ════════════════════════════════════════════════════════════════

    private bool[,] BuildCompatibilityMatrix(
        List<SolverEmployee> employees,
        List<SolverShift> shifts,
        List<(DateOnly start, DateOnly end)> weekDateRanges,
        List<SolverLogEntryDto> logs)
    {
        var compat = new bool[employees.Count, shifts.Count];

        for (int ei = 0; ei < employees.Count; ei++)
        {
            var emp = employees[ei];
            for (int si = 0; si < shifts.Count; si++)
            {
                var shift = shifts[si];
                compat[ei, si] = IsCompatible(emp, shift, weekDateRanges);
            }
        }

        // Log summary
        for (int ei = 0; ei < employees.Count; ei++)
        {
            int compatCount = 0;
            for (int si = 0; si < shifts.Count; si++)
                if (compat[ei, si]) compatCount++;

            if (compatCount == 0)
                logs.Add(Warn("Compat", $"{employees[ei].Name}: compatible with 0 shifts"));
        }

        return compat;
    }

    private bool IsCompatible(SolverEmployee emp, SolverShift shift, List<(DateOnly start, DateOnly end)> weekDateRanges)
    {
        // ── 1. Role check ──
        if (shift.RequiresChat && !emp.CanChat) return false;
        if (shift.RequiresCalls && !emp.CanCalls) return false;
        if (shift.RequiresService && !emp.CanService) return false;

        // If shift only has chat/calls but employee can only do service (no roles)
        if (!shift.RequiresService && !emp.CanChat && !emp.CanCalls) return false;

        // ── 2. Brigade compatibility ──
        // Brigade restrictions only apply to SERVICE shifts (с/у).
        // Employees with Chat/Calls roles can work chat/calls shifts at any hour,
        // regardless of their brigade's hour range.
        if (shift.RequiresService)
        {
            if (emp.Brigades.Count > 0 && shift.Brigade != null)
            {
                if (!emp.Brigades.Contains(shift.Brigade))
                    return false;
            }
            if (emp.Brigades.Count > 0 && shift.Brigade == null)
            {
                foreach (var h in shift.Hours)
                {
                    if (!IsHourInAnyBrigade(emp.Brigades, h.Hour))
                        return false;
                }
            }
        }

        // ── 3. Shift duration constraints ──
        if (emp.HasCustomShifts)
        {
            // Part-time: can only work shifts where ALL hours match their Required hours for this week
            var weekReq = emp.RequiredHoursPerWeek.GetValueOrDefault(shift.WeekIndex);
            if (weekReq == null) return false;
            foreach (var h in shift.Hours)
            {
                if (!weekReq.Contains((h.DayOfWeek, h.Hour)))
                    return false;
            }
        }
        else
        {
            // Full-time: only 10-hour shifts
            // Exempt: edge remainders (schedule boundary) and linked shifts (cross-week pairs that together form 10h)
            bool durationOk = shift.Hours.Count == 10
                || shift.IsEdgeRemainder
                || shift.LinkedShiftId.HasValue;
            if (!durationOk)
                return false;
        }

        // ── 4. Blocked hours check (per-week, using actual DayOfWeek per hour) ──
        var weekBlocked = emp.BlockedHoursPerWeek.GetValueOrDefault(shift.WeekIndex);
        if (weekBlocked != null)
        {
            foreach (var h in shift.Hours)
            {
                if (weekBlocked.Contains((h.DayOfWeek, h.Hour)))
                    return false;
            }
        }

        // ── 5. Vacation check (check ALL covered days) ──
        if (shift.WeekIndex < weekDateRanges.Count)
        {
            foreach (var d in shift.CoveredDays)
            {
                var shiftDate = weekDateRanges[shift.WeekIndex].start.AddDays(d);
                if (emp.VacationDates.Contains(shiftDate))
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Infer brigade type from shift hours and symbols.
    /// MorningSub: morning hours (3-12) WITH "ч" symbols.
    /// MorningService: morning hours (3-12) WITHOUT "ч" symbols.
    /// Day: hours in 7-16 range.
    /// Evening: hours >= 17 or < 3.
    /// </summary>
    private static string? InferBrigade(List<ShiftHour> hours)
    {
        if (hours.Count == 0) return null;

        bool hasChat = hours.Any(h => h.Symbol == "ч");
        int minHour = hours.Min(h => h.Hour);
        int maxHour = hours.Max(h => h.Hour);
        bool allMorning = hours.All(h => h.Hour >= 3 && h.Hour < 13);
        bool allDay = hours.All(h => h.Hour >= 7 && h.Hour < 17);
        bool allEvening = hours.All(h => h.Hour >= 17 || h.Hour < 3);

        if (allMorning)
            return hasChat ? "MorningSub" : "MorningService";
        if (allDay)
            return "Day";
        if (allEvening)
            return "Evening";

        // Mixed ranges (e.g. Day+Evening overlap) — return null (no brigade restriction)
        return null;
    }

    /// <summary>
    /// Check if a given hour falls within any of the employee's brigade hour ranges.
    /// MorningService / MorningSub: 3-12 (hours 3,4,5,6,7,8,9,10,11,12)
    /// Day: 7-16 (hours 7,8,...,16)
    /// Evening: 17-23 + 0-2 (wraps midnight)
    /// </summary>
    private static bool IsHourInAnyBrigade(List<string> brigades, int hour)
    {
        foreach (var brigade in brigades)
        {
            bool match = brigade switch
            {
                "MorningService" or "MorningSub" => hour >= 3 && hour < 13,
                "Day" => hour >= 7 && hour < 17,
                "Evening" => hour >= 17 || hour < 3,
                _ => false
            };
            if (match) return true;
        }
        return false;
    }

    // ════════════════════════════════════════════════════════════════
    // Pre-assignments for Required (green) cells
    // ════════════════════════════════════════════════════════════════

    private Dictionary<int, int> FindPreAssignments(
        List<SolverEmployee> employees,
        List<SolverShift> shifts,
        bool[,] compatible,
        List<SolverLogEntryDto> logs)
    {
        // shiftId -> employeeIndex
        var preAssign = new Dictionary<int, int>();

        for (int ei = 0; ei < employees.Count; ei++)
        {
            var emp = employees[ei];

            if (emp.HasCustomShifts)
            {
                // ── Part-time: MUST be assigned to ALL compatible shifts ──
                if (emp.AllRequiredHours.Count == 0) continue;

                int assigned = 0;
                for (int si = 0; si < shifts.Count; si++)
                {
                    if (!compatible[ei, si]) continue;
                    if (preAssign.ContainsKey(si)) continue; // another employee already pre-assigned

                    preAssign[si] = ei;
                    assigned++;
                }
                int totalReqHours = emp.RequiredHoursPerWeek.Values.Sum(s => s.Count);
                logs.Add(Info("PreAssign",
                    $"{emp.Name} (part-time): {assigned} shifts pre-assigned from {totalReqHours} required hours"));
            }
            else
            {
                // ── Full-time: pre-assign to shifts matching Required hours ──
                // Match Required hours directly to shifts (NOT group-by-day, which breaks
                // for cross-midnight evening shifts on consecutive days).
                if (emp.AllRequiredHours.Count == 0) continue;

                // Track days reserved by linked partner auto-assigns in other weeks
                var reservedByWeek = new Dictionary<int, HashSet<int>>();

                for (int wi = 0; wi < WeeksCount; wi++)
                {
                    // Get this week's required hours
                    var weekRequired = emp.RequiredHoursPerWeek.GetValueOrDefault(wi);
                    if (weekRequired == null || weekRequired.Count == 0) continue;

                    // Hours still unsatisfied for this week
                    var unsatisfied = new HashSet<(int day, int hour)>(weekRequired);
                    // Start with days already reserved by linked partners from previous weeks
                    var assignedPrimaryDays = reservedByWeek.TryGetValue(wi, out var reserved)
                        ? new HashSet<int>(reserved) : new HashSet<int>();

                    // Find compatible, unassigned shifts that overlap with Required hours
                    var candidates = new List<(int si, int overlap)>();
                    for (int si = 0; si < shifts.Count; si++)
                    {
                        var s = shifts[si];
                        if (s.WeekIndex != wi) continue;
                        if (!compatible[ei, si]) continue;
                        if (preAssign.ContainsKey(si)) continue;

                        int overlap = s.Hours.Count(h => unsatisfied.Contains((h.DayOfWeek, h.Hour)));
                        if (overlap > 0)
                            candidates.Add((si, overlap));
                    }

                    // Sort: most overlap first, then highest overlap RATIO (prefer specialized shifts),
                    // then shift size. Overlap ratio ensures a pure evening shift (7/7=100%) beats
                    // a Day+Evening shift (7/10=70%) when absolute overlap is equal.
                    candidates.Sort((a, b) =>
                    {
                        int cmp = b.overlap.CompareTo(a.overlap);
                        if (cmp != 0) return cmp;
                        double ratioA = (double)a.overlap / shifts[a.si].Hours.Count;
                        double ratioB = (double)b.overlap / shifts[b.si].Hours.Count;
                        cmp = ratioB.CompareTo(ratioA);
                        if (cmp != 0) return cmp;
                        return shifts[b.si].Hours.Count.CompareTo(shifts[a.si].Hours.Count);
                    });

                    foreach (var (si, _) in candidates)
                    {
                        var s = shifts[si];
                        if (assignedPrimaryDays.Contains(s.DayOfWeek)) continue; // at-most-1-per-day
                        if (preAssign.ContainsKey(si)) continue; // taken since we sorted

                        // ── Linked partner check ──
                        if (s.LinkedShiftId.HasValue)
                        {
                            int partnerId = s.LinkedShiftId.Value;
                            if (preAssign.TryGetValue(partnerId, out int partnerEmp) && partnerEmp != ei)
                                continue; // partner belongs to someone else
                            // Also check if partner's day is already taken in partner's week
                            var partner = shifts[partnerId];
                            if (reservedByWeek.TryGetValue(partner.WeekIndex, out var partnerReserved)
                                && partnerReserved.Contains(partner.DayOfWeek)
                                && !preAssign.ContainsKey(partnerId))
                                continue; // partner's day already reserved by another linked pair
                        }

                        // Recompute overlap against current unsatisfied set
                        int currentOverlap = s.Hours.Count(h => unsatisfied.Contains((h.DayOfWeek, h.Hour)));
                        if (currentOverlap == 0) continue;

                        preAssign[si] = ei;
                        assignedPrimaryDays.Add(s.DayOfWeek);

                        // Mark ALL shift hours as satisfied (including cross-midnight tail)
                        foreach (var h in s.Hours)
                            unsatisfied.Remove((h.DayOfWeek, h.Hour));

                        logs.Add(Info("PreAssign",
                            $"{emp.Name}: shift {s.Id} (week {wi}, primary={s.DayOfWeek}, " +
                            $"{s.Hours.Count}h, overlap={currentOverlap})"));

                        // ── Also pre-assign the linked partner to the same employee ──
                        if (s.LinkedShiftId.HasValue && !preAssign.ContainsKey(s.LinkedShiftId.Value))
                        {
                            int partnerId = s.LinkedShiftId.Value;
                            var partner = shifts[partnerId];
                            if (compatible[ei, partnerId])
                            {
                                preAssign[partnerId] = ei;
                                foreach (var h in partner.Hours)
                                    unsatisfied.Remove((h.DayOfWeek, h.Hour));

                                // Reserve partner's day in its week
                                int pw = partner.WeekIndex;
                                int pd = partner.DayOfWeek;
                                if (pw == wi)
                                    assignedPrimaryDays.Add(pd);
                                else
                                {
                                    if (!reservedByWeek.ContainsKey(pw))
                                        reservedByWeek[pw] = new HashSet<int>();
                                    reservedByWeek[pw].Add(pd);
                                }

                                logs.Add(Info("PreAssign",
                                    $"{emp.Name}: linked partner shift {partnerId} (week {pw}, " +
                                    $"primary={pd}, {partner.Hours.Count}h) auto-assigned"));
                            }
                        }

                        if (unsatisfied.Count == 0) break;
                    }

                    if (unsatisfied.Count > 0)
                    {
                        var byDay = unsatisfied.GroupBy(x => x.day).OrderBy(g => g.Key);
                        var summary = string.Join("; ", byDay.Select(g =>
                            $"day{g.Key}:[{string.Join(",", g.Select(x => x.hour).OrderBy(x => x))}]"));
                        logs.Add(Warn("PreAssign",
                            $"{emp.Name}: week {wi} — {unsatisfied.Count} required hours uncovered: {summary}"));
                    }
                }
            }
        }

        // ── Conflict detection: same employee, multiple shifts on same (week, primary day) ──
        var empDayAssign = new Dictionary<(int empIdx, int week, int day), List<int>>();
        foreach (var (si, empIdx) in preAssign)
        {
            var s = shifts[si];
            var key = (empIdx, s.WeekIndex, s.DayOfWeek);
            if (!empDayAssign.ContainsKey(key))
                empDayAssign[key] = new List<int>();
            empDayAssign[key].Add(si);
        }
        foreach (var (key, sIds) in empDayAssign)
        {
            if (sIds.Count > 1)
                logs.Add(Err("PreAssign",
                    $"CONFLICT-DAY: {employees[key.empIdx].Name} has {sIds.Count} pre-assigned shifts " +
                    $"on week {key.week} day {key.day}: shifts [{string.Join(",", sIds)}]"));
        }

        // ── Conflict detection: linked shifts assigned to different employees ──
        for (int si = 0; si < shifts.Count; si++)
        {
            var s = shifts[si];
            if (!s.LinkedShiftId.HasValue) continue;
            int si2 = s.LinkedShiftId.Value;
            if (si2 <= si) continue; // check each pair once

            bool has1 = preAssign.TryGetValue(si, out int emp1);
            bool has2 = preAssign.TryGetValue(si2, out int emp2);

            if (has1 && has2 && emp1 != emp2)
                logs.Add(Err("PreAssign",
                    $"CONFLICT-LINK: shift {si} → {employees[emp1].Name}, linked shift {si2} → {employees[emp2].Name}"));
            else if (has1 && !has2)
                logs.Add(Warn("PreAssign",
                    $"LINK-PARTIAL: shift {si} → {employees[emp1].Name}, but linked shift {si2} is unassigned"));
            else if (!has1 && has2)
                logs.Add(Warn("PreAssign",
                    $"LINK-PARTIAL: shift {si2} → {employees[emp2].Name}, but linked shift {si} is unassigned"));
        }

        // ── Conflict detection: MaxConsecutiveDays violation from pre-assignments ──
        for (int ei = 0; ei < employees.Count; ei++)
        {
            var emp = employees[ei];
            int maxC = emp.MaxConsecutiveDays;
            if (maxC <= 0) continue;

            var workDays = new HashSet<int>(); // global day indices
            foreach (var (si, empIdx) in preAssign)
            {
                if (empIdx != ei) continue;
                var s = shifts[si];
                if (s.IsCrossWeekContinuation) continue;
                int gd = s.WeekIndex * DaysPerWeek + s.DayOfWeek;
                workDays.Add(gd);
            }

            // Check for runs exceeding maxC
            var sorted = workDays.OrderBy(x => x).ToList();
            int run = 1;
            for (int i = 1; i < sorted.Count; i++)
            {
                if (sorted[i] == sorted[i - 1] + 1) run++;
                else run = 1;

                if (run > maxC)
                    logs.Add(Err("PreAssign",
                        $"CONFLICT-CONSEC: {emp.Name} has {run} consecutive pre-assigned days " +
                        $"(max={maxC}), days [{string.Join(",", sorted.Skip(i - run + 1).Take(run))}]"));
            }
        }

        return preAssign;
    }

    // ════════════════════════════════════════════════════════════════
    // CP-SAT Solver
    // ════════════════════════════════════════════════════════════════

    private async Task<(Dictionary<int, int> assignments, HashSet<int> unfilled)> SolveCpSat(
        List<SolverEmployee> employees,
        List<SolverShift> shifts,
        bool[,] compatible,
        Dictionary<int, int> preAssignments,
        List<(DateOnly start, DateOnly end)> weekDateRanges,
        List<SolverLogEntryDto> logs)
    {
        return await BuildAndSolve(employees, shifts, compatible, preAssignments, weekDateRanges, logs, useMaxConsecutive: true);
    }

    private async Task<(Dictionary<int, int> assignments, HashSet<int> unfilled)> SolveCpSatRelaxed(
        List<SolverEmployee> employees,
        List<SolverShift> shifts,
        bool[,] compatible,
        List<(DateOnly start, DateOnly end)> weekDateRanges,
        List<SolverLogEntryDto> logs)
    {
        return await BuildAndSolve(employees, shifts, compatible, new Dictionary<int, int>(), weekDateRanges, logs, useMaxConsecutive: false);
    }

    private async Task<(Dictionary<int, int> assignments, HashSet<int> unfilled)> BuildAndSolve(
        List<SolverEmployee> employees,
        List<SolverShift> shifts,
        bool[,] compatible,
        Dictionary<int, int> preAssignments,
        List<(DateOnly start, DateOnly end)> weekDateRanges,
        List<SolverLogEntryDto> logs,
        bool useMaxConsecutive)
    {
        int E = employees.Count;
        int S = shifts.Count;

        if (E == 0 || S == 0)
        {
            logs.Add(Err("Solver", $"Nothing to solve: {E} employees, {S} shifts"));
            return (new Dictionary<int, int>(), Enumerable.Range(0, S).ToHashSet());
        }

        // ── Pre-process: enforce linked-pair consistency ──
        // If employee is compatible with only one side of a linked pair, remove both
        for (int si = 0; si < S; si++)
        {
            var shift = shifts[si];
            if (!shift.LinkedShiftId.HasValue || shift.LinkedShiftId.Value <= shift.Id) continue;
            int si2 = shift.LinkedShiftId.Value;
            for (int ei = 0; ei < E; ei++)
            {
                if (compatible[ei, si] != compatible[ei, si2])
                {
                    compatible[ei, si] = false;
                    compatible[ei, si2] = false;
                }
            }
        }

        // ── Build sparse lookup: per-shift compatible employees, per-employee compatible shifts ──
        var compatEmpsPerShift = new List<int>[S];
        var compatShiftsPerEmp = new List<int>[E];
        int compatCount = 0;

        for (int si = 0; si < S; si++) compatEmpsPerShift[si] = new List<int>();
        for (int ei = 0; ei < E; ei++) compatShiftsPerEmp[ei] = new List<int>();

        for (int ei = 0; ei < E; ei++)
            for (int si = 0; si < S; si++)
                if (compatible[ei, si])
                {
                    compatEmpsPerShift[si].Add(ei);
                    compatShiftsPerEmp[ei].Add(si);
                    compatCount++;
                }

        int incompatCount = E * S - compatCount;
        logs.Add(Info("Model", $"Incompatible pairs: {incompatCount} / {E * S} (creating {compatCount} variables, saved {incompatCount})"));

        var model = new CpModel();

        // ── Decision variables: ONLY for compatible (employee, shift) pairs ──
        var assign = new Dictionary<(int ei, int si), BoolVar>(compatCount);
        for (int ei = 0; ei < E; ei++)
            foreach (int si in compatShiftsPerEmp[ei])
                assign[(ei, si)] = model.NewBoolVar($"a_{ei}_{si}");

        // Unfilled variable per shift
        var unfilled = new BoolVar[S];
        for (int si = 0; si < S; si++)
            unfilled[si] = model.NewBoolVar($"u_{si}");

        // ── Pre-assignments (Required cells) ──
        foreach (var (shiftIdx, empIdx) in preAssignments)
        {
            if (assign.TryGetValue((empIdx, shiftIdx), out var av))
                model.Add(av == 1);
            model.Add(unfilled[shiftIdx] == 0);
        }

        // ── Constraint 1: each shift assigned to exactly one employee OR unfilled ──
        for (int si = 0; si < S; si++)
        {
            var vars = new List<ILiteral>();
            foreach (int ei in compatEmpsPerShift[si])
                vars.Add(assign[(ei, si)]);
            vars.Add(unfilled[si]);
            model.AddExactlyOne(vars);
        }

        // ── Constraint 2: each employee ≤ 1 shift per (week, day) ──
        var shiftsByWeekDay = new Dictionary<(int wi, int d), List<int>>();
        for (int si = 0; si < S; si++)
        {
            var shift = shifts[si];
            if (shift.IsCrossWeekContinuation) continue;
            var key = (shift.WeekIndex, shift.DayOfWeek);
            if (!shiftsByWeekDay.ContainsKey(key))
                shiftsByWeekDay[key] = new List<int>();
            shiftsByWeekDay[key].Add(si);
        }

        foreach (var ((wi, d), shiftIds) in shiftsByWeekDay)
        {
            for (int ei = 0; ei < E; ei++)
            {
                var dayVars = shiftIds
                    .Where(si => assign.ContainsKey((ei, si)))
                    .Select(si => assign[(ei, si)])
                    .ToArray();
                if (dayVars.Length > 1)
                    model.Add(LinearExpr.Sum(dayVars) <= 1);
            }
        }

        // ── Constraint 3: Cross-week linking ──
        int linkCount = 0;
        for (int si = 0; si < S; si++)
        {
            var shift = shifts[si];
            if (!shift.LinkedShiftId.HasValue || shift.LinkedShiftId.Value <= shift.Id) continue;
            int si2 = shift.LinkedShiftId.Value;
            // Only employees compatible with BOTH sides (guaranteed by pre-processing above)
            foreach (int ei in compatEmpsPerShift[si])
            {
                if (assign.ContainsKey((ei, si2)))
                    model.Add(assign[(ei, si)] == assign[(ei, si2)]);
            }
            linkCount++;
        }
        if (linkCount > 0)
            logs.Add(Info("Model", $"Cross-week linked shift pairs: {linkCount}"));

        // ── Constraint 4: MaxConsecutiveDays (across weeks) ──
        int totalDays = WeeksCount * DaysPerWeek; // 42
        var works = new BoolVar[E, totalDays];
        for (int ei = 0; ei < E; ei++)
        {
            for (int gd = 0; gd < totalDays; gd++)
            {
                int wi = gd / DaysPerWeek;
                int dd = gd % DaysPerWeek;
                var key = (wi, dd);
                works[ei, gd] = model.NewBoolVar($"w_{ei}_{gd}");

                if (shiftsByWeekDay.TryGetValue(key, out var dayShiftIds) && dayShiftIds.Count > 0)
                {
                    var dayVars = dayShiftIds.Distinct()
                        .Where(si => assign.ContainsKey((ei, si)))
                        .Select(si => assign[(ei, si)])
                        .ToArray();

                    if (dayVars.Length > 0)
                    {
                        model.Add(LinearExpr.Sum(dayVars) >= 1).OnlyEnforceIf(works[ei, gd]);
                        model.Add(LinearExpr.Sum(dayVars) == 0).OnlyEnforceIf(works[ei, gd].Not());
                    }
                    else
                    {
                        model.Add(works[ei, gd] == 0);
                    }
                }
                else
                {
                    model.Add(works[ei, gd] == 0);
                }
            }
        }

        if (useMaxConsecutive)
        {
            for (int ei = 0; ei < E; ei++)
            {
                int maxC = Math.Max(employees[ei].MaxConsecutiveDays, 1);
                int windowSize = maxC + 1;
                for (int start = 0; start <= totalDays - windowSize; start++)
                {
                    var window = new BoolVar[windowSize];
                    for (int k = 0; k < windowSize; k++)
                        window[k] = works[ei, start + k];
                    model.Add(LinearExpr.Sum(window) <= maxC);
                }
            }
            logs.Add(Info("Model", "MaxConsecutiveDays constraint: ENABLED"));
        }
        else
        {
            logs.Add(Warn("Model", "MaxConsecutiveDays constraint: DISABLED (relaxed mode)"));
        }

        // ── Constraint 5: Minimum 9h rest between shifts ──
        // For each pair of shifts where the gap between end of s1 and start of s2 is < 9 empty cells,
        // forbid assigning both to the same employee.
        var absStartH = new int[S];
        var absEndH = new int[S];
        for (int si = 0; si < S; si++)
        {
            var shift = shifts[si];
            int weekOff = shift.WeekIndex * HoursPerWeek;
            absStartH[si] = shift.Hours.Min(h => weekOff + h.DayOfWeek * HoursPerDay + h.Hour);
            absEndH[si] = shift.Hours.Max(h => weekOff + h.DayOfWeek * HoursPerDay + h.Hour);
        }

        int restConstraintCount = 0;
        for (int s1 = 0; s1 < S; s1++)
        {
            for (int s2 = s1 + 1; s2 < S; s2++)
            {
                // Skip linked pairs (same physical shift split across weeks)
                if (shifts[s1].LinkedShiftId == shifts[s2].Id) continue;

                int gap12 = absStartH[s2] - absEndH[s1];
                int gap21 = absStartH[s1] - absEndH[s2];

                bool conflict = (gap12 > 0 && gap12 < MinRestGap) || (gap21 > 0 && gap21 < MinRestGap);
                if (!conflict) continue;

                // Forbid co-assignment for every employee compatible with both
                foreach (int ei in compatEmpsPerShift[s1])
                {
                    if (assign.ContainsKey((ei, s1)) && assign.ContainsKey((ei, s2)))
                    {
                        model.Add(assign[(ei, s1)] + assign[(ei, s2)] <= 1);
                        restConstraintCount++;
                    }
                }
            }
        }
        logs.Add(Info("Model", $"MinRest constraint (9h gap): {restConstraintCount} pairwise forbids"));

        // ── Objective: minimize penalties ──
        var objectiveTerms = new List<LinearExpr>();

        // Unfilled penalty
        objectiveTerms.Add(LinearExpr.Sum(unfilled.Cast<BoolVar>().ToArray()) * UnfilledPenalty);

        // Wish penalties per employee
        var empPenaltyVars = new IntVar[E];
        for (int ei = 0; ei < E; ei++)
        {
            var emp = employees[ei];
            var terms = new List<LinearExpr>();

            foreach (int si in compatShiftsPerEmp[ei])
            {
                var shift = shifts[si];
                int penalty = ComputeShiftWishPenalty(emp, shift);
                if (penalty > 0)
                    terms.Add(assign[(ei, si)] * penalty);
            }

            empPenaltyVars[ei] = model.NewIntVar(0, 1000000, $"ep_{ei}");
            if (terms.Count > 0)
                model.Add(empPenaltyVars[ei] == LinearExpr.Sum(terms));
            else
                model.Add(empPenaltyVars[ei] == 0);

            objectiveTerms.Add(empPenaltyVars[ei]);
        }

        // TargetDaysPerWeek deviation penalty + hard cap at target+1
        // Vacation-aware: reduce weekly target proportionally to vacation days in that week
        var weeklyTargets = new int[E, WeeksCount]; // adjusted target per employee per week
        for (int ei = 0; ei < E; ei++)
        {
            var emp = employees[ei];
            for (int wi = 0; wi < WeeksCount; wi++)
            {
                // Count vacation days in this week
                int vacDaysInWeek = 0;
                if (wi < weekDateRanges.Count)
                {
                    var weekStart = weekDateRanges[wi].start;
                    for (int dd = 0; dd < DaysPerWeek; dd++)
                    {
                        if (emp.VacationDates.Contains(weekStart.AddDays(dd)))
                            vacDaysInWeek++;
                    }
                }

                // Proportional target: target × (7 − vacDays) / 7, rounded
                int adjTarget = vacDaysInWeek == 0
                    ? emp.TargetDaysPerWeek
                    : (int)Math.Round((double)emp.TargetDaysPerWeek * (DaysPerWeek - vacDaysInWeek) / DaysPerWeek);
                weeklyTargets[ei, wi] = adjTarget;

                var weekDayVars = new List<BoolVar>();
                for (int dd = 0; dd < DaysPerWeek; dd++)
                {
                    int gd = wi * DaysPerWeek + dd;
                    weekDayVars.Add(works[ei, gd]);
                }

                var daysWorked = model.NewIntVar(0, 7, $"dw_{ei}_{wi}");
                model.Add(daysWorked == LinearExpr.Sum(weekDayVars));

                // Hard cap: no employee works more than adjustedTarget+1 days per week
                model.Add(daysWorked <= adjTarget + 1);

                var overTarget = model.NewIntVar(0, 7, $"ot_{ei}_{wi}");
                var underTarget = model.NewIntVar(0, 7, $"ut_{ei}_{wi}");
                model.Add(daysWorked - adjTarget == overTarget - underTarget);

                objectiveTerms.Add((overTarget + underTarget) * TargetDeviationPenalty);
            }
        }

        // ── Determine full-month weeks (shared by role diversity + total balance) ──
        int targetMonth = weekDateRanges.Count >= 2 ? weekDateRanges[1].start.Month : weekDateRanges[0].start.Month;
        var fullMonthWeeks = new List<int>();
        for (int wi = 0; wi < WeeksCount && wi < weekDateRanges.Count; wi++)
        {
            if (weekDateRanges[wi].start.Month == targetMonth && weekDateRanges[wi].end.Month == targetMonth)
                fullMonthWeeks.Add(wi);
        }
        logs.Add(Info("Balance", $"Target month={targetMonth}, fullMonthWeeks=[{string.Join(",", fullMonthWeeks)}]"));

        // ── Role diversity: even distribution of roles for multi-role employees ──
        // Role indices: 0=Chat, 1=Calls, 2=Service
        int roleDivConstraints = 0;
        for (int ei = 0; ei < E; ei++)
        {
            var emp = employees[ei];
            var empRoles = new List<int>();
            if (emp.CanChat) empRoles.Add(0);
            if (emp.CanCalls) empRoles.Add(1);
            if (emp.CanService) empRoles.Add(2);

            if (empRoles.Count < 2) continue;

            // ── Weekly role balance: penalize max−min across roles ──
            for (int wi = 0; wi < WeeksCount; wi++)
            {
                var weekRoleCounts = new IntVar[empRoles.Count];

                for (int r = 0; r < empRoles.Count; r++)
                {
                    int roleIdx = empRoles[r];
                    var roleVars = new List<BoolVar>();

                    foreach (int si in compatShiftsPerEmp[ei])
                    {
                        var shift = shifts[si];
                        if (shift.WeekIndex != wi) continue;

                        bool hasRole = roleIdx switch
                        {
                            0 => shift.RequiresChat,
                            1 => shift.RequiresCalls,
                            _ => shift.RequiresService
                        };
                        if (hasRole)
                            roleVars.Add(assign[(ei, si)]);
                    }

                    weekRoleCounts[r] = model.NewIntVar(0, 7, $"wrc_{ei}_{wi}_{roleIdx}");
                    if (roleVars.Count > 0)
                        model.Add(weekRoleCounts[r] == LinearExpr.Sum(roleVars));
                    else
                        model.Add(weekRoleCounts[r] == 0);
                }

                var wkMin = model.NewIntVar(0, 7, $"wrcn_{ei}_{wi}");
                var wkMax = model.NewIntVar(0, 7, $"wrcx_{ei}_{wi}");
                model.AddMinEquality(wkMin, weekRoleCounts);
                model.AddMaxEquality(wkMax, weekRoleCounts);

                var wkImb = model.NewIntVar(0, 7, $"wri_{ei}_{wi}");
                model.Add(wkImb == wkMax - wkMin);
                objectiveTerms.Add(wkImb * RoleDiversityPenalty);
                roleDivConstraints++;
            }

            // ── Monthly role balance (3+ roles): penalize max−min across full-month weeks ──
            if (empRoles.Count >= 3 && fullMonthWeeks.Count > 0)
            {
                var monthRoleCounts = new IntVar[empRoles.Count];

                for (int r = 0; r < empRoles.Count; r++)
                {
                    int roleIdx = empRoles[r];
                    var roleVars = new List<BoolVar>();

                    foreach (int wi in fullMonthWeeks)
                    {
                        foreach (int si in compatShiftsPerEmp[ei])
                        {
                            var shift = shifts[si];
                            if (shift.WeekIndex != wi) continue;

                            bool hasRole = roleIdx switch
                            {
                                0 => shift.RequiresChat,
                                1 => shift.RequiresCalls,
                                _ => shift.RequiresService
                            };
                            if (hasRole)
                                roleVars.Add(assign[(ei, si)]);
                        }
                    }

                    monthRoleCounts[r] = model.NewIntVar(0, 42, $"mrc_{ei}_{roleIdx}");
                    if (roleVars.Count > 0)
                        model.Add(monthRoleCounts[r] == LinearExpr.Sum(roleVars));
                    else
                        model.Add(monthRoleCounts[r] == 0);
                }

                var moMin = model.NewIntVar(0, 42, $"mrcn_{ei}");
                var moMax = model.NewIntVar(0, 42, $"mrcx_{ei}");
                model.AddMinEquality(moMin, monthRoleCounts);
                model.AddMaxEquality(moMax, monthRoleCounts);

                var moImb = model.NewIntVar(0, 42, $"mri_{ei}");
                model.Add(moImb == moMax - moMin);
                objectiveTerms.Add(moImb * RoleMonthDiversityPenalty);
                roleDivConstraints++;
            }
        }
        logs.Add(Info("Model", $"Role diversity: {roleDivConstraints} imbalance terms"));

        // ── Total balance: hard cap scoped to FULL MONTH weeks only ──
        for (int ei = 0; ei < E; ei++)
        {
            var emp = employees[ei];
            if (emp.HasCustomShifts) continue;

            // Sum days only from full-month weeks
            var monthDayVars = new List<BoolVar>();
            int monthTarget = 0;
            int monthVacDays = 0;
            foreach (int wi in fullMonthWeeks)
            {
                for (int dd = 0; dd < DaysPerWeek; dd++)
                {
                    int gd = wi * DaysPerWeek + dd;
                    monthDayVars.Add(works[ei, gd]);
                }
                monthTarget += weeklyTargets[ei, wi];
                var weekStart = weekDateRanges[wi].start;
                for (int dd = 0; dd < DaysPerWeek; dd++)
                {
                    if (emp.VacationDates.Contains(weekStart.AddDays(dd)))
                        monthVacDays++;
                }
            }

            if (monthDayVars.Count == 0) continue;

            var monthDW = model.NewIntVar(0, monthDayVars.Count, $"md_{ei}");
            model.Add(monthDW == LinearExpr.Sum(monthDayVars));

            // Hard cap: total shifts in full-month weeks ≤ target for those weeks.
            // A 5-day week is only possible if compensated by a 3-day week WITHIN the month.
            model.Add(monthDW <= monthTarget);

            // Soft penalty: penalize over-target (30/day) as belt-and-suspenders
            var totalOver = model.NewIntVar(0, monthDayVars.Count, $"to_{ei}");
            var totalUnder = model.NewIntVar(0, monthDayVars.Count, $"tu_{ei}");
            model.Add(monthDW - monthTarget == totalOver - totalUnder);
            objectiveTerms.Add(totalOver * 30);

            logs.Add(Info("Balance",
                $"{emp.Name}: monthTarget={monthTarget} (fullWeeks={fullMonthWeeks.Count}, vacDays={monthVacDays}), " +
                $"weekTargets=[{string.Join(",", Enumerable.Range(0, WeeksCount).Select(w => weeklyTargets[ei, w]))}]"));
        }

        // Fairness: minimize max employee penalty
        var maxEmpPenalty = model.NewIntVar(0, 1000000, "maxEmpPen");
        for (int ei = 0; ei < E; ei++)
            model.Add(maxEmpPenalty >= empPenaltyVars[ei]);
        objectiveTerms.Add(maxEmpPenalty * FairnessWeight);

        model.Minimize(LinearExpr.Sum(objectiveTerms));

        // ── Validate model ──
        var validation = model.Validate();
        if (!string.IsNullOrEmpty(validation))
        {
            logs.Add(Err("Validate", $"Model validation error: {validation}"));
        }
        else
        {
            logs.Add(Info("Validate", "Model validation passed"));
        }

        // ── Solve ──
        var solver = new CpSolver();
        solver.StringParameters = "max_time_in_seconds:300, num_workers:4, random_seed:42";

        logs.Add(Info("Solver", $"Model: {E} emp × {S} shifts, vars={assign.Count} (was {E * S}), preAssign={preAssignments.Count}, maxConsec={useMaxConsecutive}"));

        var status = await Task.Run(() => solver.Solve(model));

        logs.Add(Info("Solver", $"Status: {status} ({(int)status}), wallTime: {solver.WallTime():F1}s" +
            (status is CpSolverStatus.Optimal or CpSolverStatus.Feasible ? $", obj: {solver.ObjectiveValue}" : "")));

        // ── Extract solution ──
        var result = new Dictionary<int, int>();
        var unfilledSet = new HashSet<int>();

        if (status is CpSolverStatus.Optimal or CpSolverStatus.Feasible)
        {
            for (int si = 0; si < S; si++)
            {
                bool assigned = false;
                foreach (int ei in compatEmpsPerShift[si])
                {
                    if (solver.Value(assign[(ei, si)]) == 1)
                    {
                        result[si] = ei;
                        assigned = true;
                        break;
                    }
                }
                if (!assigned)
                    unfilledSet.Add(si);
            }
            logs.Add(Info("Result", $"Assigned: {result.Count}, unfilled: {unfilledSet.Count}"));
        }
        else
        {
            logs.Add(Err("Solver", $"No solution! Status={status}. " +
                (status == CpSolverStatus.Infeasible
                    ? "The constraints are contradictory — likely pre-assignments conflict with MaxConsecutiveDays or at-most-1-shift-per-day."
                    : status == CpSolverStatus.ModelInvalid
                        ? "The model itself is structurally invalid."
                        : "Solver timed out without finding a feasible solution.")));
            for (int si = 0; si < S; si++)
                unfilledSet.Add(si);
        }

        return (result, unfilledSet);
    }

    // ════════════════════════════════════════════════════════════════
    // Wish penalty for a single shift-employee pair
    // ════════════════════════════════════════════════════════════════

    private int ComputeShiftWishPenalty(SolverEmployee emp, SolverShift shift)
    {
        if (emp.CanWork.Length == 0 && emp.WantsToWork.Length == 0)
            return 0;

        // Blue-exempt: if employee doesn't have enough wantsToWork hours to fill
        // all their target shifts (e.g. 4×10=40h), blue hours are unavoidable → no penalty
        int totalWantHours = emp.WantsToWork.Count(w => w);
        int shiftDuration = emp.HasCustomShifts ? 0 : 10;
        bool blueExempt = totalWantHours < emp.TargetDaysPerWeek * shiftDuration;

        int penalty = 0;
        foreach (var h in shift.Hours)
        {
            int wishIdx = h.DayOfWeek * HoursPerDay + h.Hour;
            bool canWork = wishIdx < emp.CanWork.Length && emp.CanWork[wishIdx];
            bool wantsToWork = wishIdx < emp.WantsToWork.Length && emp.WantsToWork[wishIdx];

            // Skip Required/Blocked (already handled as hard constraints)
            var shiftReq = emp.RequiredHoursPerWeek.GetValueOrDefault(shift.WeekIndex);
            var shiftBlk = emp.BlockedHoursPerWeek.GetValueOrDefault(shift.WeekIndex);
            if (shiftReq != null && shiftReq.Contains((h.DayOfWeek, h.Hour))) continue;
            if (shiftBlk != null && shiftBlk.Contains((h.DayOfWeek, h.Hour))) continue;

            if (!canWork && !wantsToWork)
                penalty += WhitePenalty;
            else if (canWork && !wantsToWork && !blueExempt)
                penalty += BluePenalty;
            // wantsToWork → 0 penalty (or blueExempt → 0 for blue)
        }
        return penalty;
    }

    // ════════════════════════════════════════════════════════════════
    // Build result
    // ════════════════════════════════════════════════════════════════

    private SolverResultDto BuildResult(
        List<SolverEmployee> employees,
        List<SolverShift> shifts,
        Dictionary<int, int> assignments,
        HashSet<int> unfilled,
        SkeletonTemplateDto skeleton,
        List<SolverLogEntryDto> logs,
        long durationMs,
        List<(DateOnly start, DateOnly end)> weekDateRanges,
        int year,
        int month)
    {
        bool success = assignments.Count > 0;
        int targetMonth = month + 1; // 0-based from frontend → 1-based for DateOnly

        // Build weeks with employee rows
        var weeks = new List<SolverWeekResultDto>();
        var empShiftCounts = new int[employees.Count];
        var empWhitePen = new int[employees.Count];
        var empBluePen = new int[employees.Count];
        var empWhiteCount = new int[employees.Count];
        var empBlueCount = new int[employees.Count];
        var empMonthlyHours = new int[employees.Count];

        // Initialize week results
        for (int wi = 0; wi < WeeksCount; wi++)
        {
            var weekResult = new SolverWeekResultDto { WeekIndex = wi };
            for (int ei = 0; ei < employees.Count; ei++)
            {
                weekResult.Rows.Add(new SolverEmployeeRowDto
                {
                    EmployeeName = employees[ei].Name,
                    Cells = new string?[HoursPerWeek]
                });
            }
            weeks.Add(weekResult);
        }

        // Pre-compute blue-exempt flag per employee (same logic as ComputeShiftWishPenalty)
        var blueExempt = new bool[employees.Count];
        for (int ei = 0; ei < employees.Count; ei++)
        {
            var emp = employees[ei];
            int totalWantHours = emp.WantsToWork.Count(w => w);
            int shiftDur = emp.HasCustomShifts ? 0 : 10;
            blueExempt[ei] = totalWantHours < emp.TargetDaysPerWeek * shiftDur;
        }

        // Fill in assignments
        int totalPenalty = 0;
        int totalWishCheckable = 0;
        int totalWishMatch = 0;

        foreach (var (shiftIdx, empIdx) in assignments)
        {
            var shift = shifts[shiftIdx];
            var emp = employees[empIdx];
            empShiftCounts[empIdx]++;

            var weekRow = weeks[shift.WeekIndex].Rows[empIdx];

            foreach (var h in shift.Hours)
            {
                // Use h.DayOfWeek for correct cross-midnight cell placement
                int cellIdx = h.DayOfWeek * HoursPerDay + h.Hour;
                weekRow.Cells[cellIdx] = h.Symbol;

                // Count monthly hours (check each hour's actual day)
                if (shift.WeekIndex < weekDateRanges.Count)
                {
                    var hourDate = weekDateRanges[shift.WeekIndex].start.AddDays(h.DayOfWeek);
                    if (hourDate.Year == year && hourDate.Month == targetMonth)
                        empMonthlyHours[empIdx]++;
                }

                // Compute penalty stats
                int wishIdx = h.DayOfWeek * HoursPerDay + h.Hour;
                bool canWork = wishIdx < emp.CanWork.Length && emp.CanWork[wishIdx];
                bool wantsToWork = wishIdx < emp.WantsToWork.Length && emp.WantsToWork[wishIdx];

                var reqW = emp.RequiredHoursPerWeek.GetValueOrDefault(shift.WeekIndex);
                var blkW = emp.BlockedHoursPerWeek.GetValueOrDefault(shift.WeekIndex);
                if ((reqW != null && reqW.Contains((h.DayOfWeek, h.Hour))) ||
                    (blkW != null && blkW.Contains((h.DayOfWeek, h.Hour))))
                    continue;

                totalWishCheckable++;
                if (wantsToWork)
                {
                    totalWishMatch++;
                }
                else if (canWork)
                {
                    totalWishMatch++; // still acceptable
                    if (!blueExempt[empIdx])
                    {
                        empBluePen[empIdx] += BluePenalty;
                        empBlueCount[empIdx]++;
                        totalPenalty += BluePenalty;
                    }
                }
                else
                {
                    empWhitePen[empIdx] += WhitePenalty;
                    empWhiteCount[empIdx]++;
                    totalPenalty += WhitePenalty;
                }
            }
        }

        // Work days per week — count unique days worked (a cross-midnight shift covers 2 days)
        var empWorkDaysSets = new HashSet<int>[employees.Count, WeeksCount];
        for (int ei = 0; ei < employees.Count; ei++)
            for (int wi = 0; wi < WeeksCount; wi++)
                empWorkDaysSets[ei, wi] = new HashSet<int>();

        foreach (var (shiftIdx, empIdx) in assignments)
        {
            var shift = shifts[shiftIdx];
            foreach (int d in shift.CoveredDays)
                empWorkDaysSets[empIdx, shift.WeekIndex].Add(d);
        }

        var empWorkDaysPerWeek = new int[employees.Count, WeeksCount];
        for (int ei = 0; ei < employees.Count; ei++)
            for (int wi = 0; wi < WeeksCount; wi++)
                empWorkDaysPerWeek[ei, wi] = empWorkDaysSets[ei, wi].Count;

        // Log unfilled shifts
        if (unfilled.Count > 0)
        {
            var byWeekDay = unfilled.Select(si => shifts[si])
                .GroupBy(s => (s.WeekIndex, s.DayOfWeek))
                .OrderBy(g => g.Key.WeekIndex * 7 + g.Key.DayOfWeek);

            foreach (var group in byWeekDay)
            {
                var dayNames = new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };
                logs.Add(Warn("Unfilled",
                    $"Week {group.Key.WeekIndex + 1}, {dayNames[group.Key.DayOfWeek]}: {group.Count()} unfilled shifts"));
            }
        }

        // Employee stats
        var empStats = new List<SolverEmployeeStat>();
        for (int ei = 0; ei < employees.Count; ei++)
        {
            int totalWorkDays = 0;
            for (int wi = 0; wi < WeeksCount; wi++)
                totalWorkDays += empWorkDaysPerWeek[ei, wi];

            empStats.Add(new SolverEmployeeStat
            {
                Name = employees[ei].Name,
                AssignedShifts = empShiftCounts[ei],
                WhitePenalty = empWhitePen[ei],
                BluePenalty = empBluePen[ei],
                TotalPenalty = empWhitePen[ei] + empBluePen[ei],
                WhiteCount = empWhiteCount[ei],
                BlueCount = empBlueCount[ei],
                WorkDaysPerWeekAvg = WeeksCount > 0 ? Math.Round((double)totalWorkDays / WeeksCount, 1) : 0,
                TargetDaysPerWeek = employees[ei].TargetDaysPerWeek,
                MonthlyHours = empMonthlyHours[ei],
            });
        }
        empStats = empStats.OrderByDescending(s => s.TotalPenalty).ToList();

        double wishPct = totalWishCheckable > 0
            ? Math.Round((double)totalWishMatch / totalWishCheckable * 100, 1)
            : 100;

        return new SolverResultDto
        {
            Success = success,
            DurationMs = (int)durationMs,
            TotalPenalty = totalPenalty,
            UnfilledShifts = unfilled.Count,
            TotalShifts = shifts.Count,
            TotalEmployees = employees.Count,
            WishFulfillmentPct = wishPct,
            Weeks = weeks,
            Logs = logs,
            EmployeeStats = empStats,
        };
    }

    // ── Logging helpers ──
    private static SolverLogEntryDto Info(string cat, string msg) => new() { Level = "Info", Category = cat, Message = msg };
    private static SolverLogEntryDto Warn(string cat, string msg) => new() { Level = "Warning", Category = cat, Message = msg };
    private static SolverLogEntryDto Err(string cat, string msg) => new() { Level = "Error", Category = cat, Message = msg };
}
