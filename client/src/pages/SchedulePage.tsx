import { useEffect, useState, useMemo, useCallback } from 'react';
import { sheetsApi, employeesApi, weeklyConstraintsApi, solverApi } from '../services/api';
import type { SkeletonTemplateDto, SkeletonWeek, EmployeeListDto, WishScheduleDto, WeeklyHourConstraintDto, SolverResultDto, SolverRunListDto, ExportScheduleRequest } from '../types';

const DAY_NAMES_RU = ['Пн', 'Вт', 'Ср', 'Чт', 'Пт', 'Сб', 'Вс'];
const HOURS_PER_DAY = 24;
const DAYS_PER_WEEK = 7;
const HOURS_PER_WEEK = HOURS_PER_DAY * DAYS_PER_WEEK;
const WEEKS_COUNT = 6;

const MONTH_NAMES = [
  'Январь', 'Февраль', 'Март', 'Апрель', 'Май', 'Июнь',
  'Июль', 'Август', 'Сентябрь', 'Октябрь', 'Ноябрь', 'Декабрь',
];

type PenaltyMode = 'strict' | 'ideal';

const cellColor = (sym: string | null): string => {
  if (!sym) return 'bg-white';
  switch (sym) {
    case 'ч': return 'bg-amber-300';
    case '1': return 'bg-emerald-300';
    case 'с': return 'bg-red-300';
    case 'у': return 'bg-red-400';
    default: return 'bg-gray-200';
  }
};

const cellLabel = (sym: string | null): string => {
  if (!sym) return '';
  switch (sym) {
    case 'ч': return 'Чат';
    case '1': return 'Звонки';
    case 'с': return 'Сервисная';
    case 'у': return 'Универсальная';
    default: return sym;
  }
};

function getMonday(d: Date): Date {
  const copy = new Date(d);
  const day = copy.getDay();
  const diff = day === 0 ? 6 : day - 1;
  copy.setDate(copy.getDate() - diff);
  return copy;
}

function getWeekRanges(year: number, month: number): { start: Date; end: Date }[] {
  const firstDay = new Date(year, month, 1);
  const monday = getMonday(firstDay);
  const ranges: { start: Date; end: Date }[] = [];
  for (let i = 0; i < WEEKS_COUNT; i++) {
    const start = new Date(monday);
    start.setDate(start.getDate() + i * 7);
    const end = new Date(start);
    end.setDate(end.getDate() + 6);
    ranges.push({ start, end });
  }
  return ranges;
}

interface DayInfo {
  date: Date;
  dateStr: string;
  dayName: string;
  isOtherMonth: boolean;
  dayInWeek: number;
}

function buildWeekDayInfos(range: { start: Date; end: Date }, selectedMonth: number): DayInfo[] {
  const infos: DayInfo[] = [];
  for (let d = 0; d < DAYS_PER_WEEK; d++) {
    const date = new Date(range.start);
    date.setDate(date.getDate() + d);
    infos.push({
      date,
      dateStr: `${String(date.getDate()).padStart(2, '0')}.${String(date.getMonth() + 1).padStart(2, '0')}.${date.getFullYear()}`,
      dayName: DAY_NAMES_RU[d],
      isOtherMonth: date.getMonth() !== selectedMonth,
      dayInWeek: d,
    });
  }
  return infos;
}

function computeWeekSummary(week: SkeletonWeek) {
  const total = new Array(HOURS_PER_WEEK).fill(0);
  const chat = new Array(HOURS_PER_WEEK).fill(0);
  const calls = new Array(HOURS_PER_WEEK).fill(0);
  const service = new Array(HOURS_PER_WEEK).fill(0);

  for (const row of week.rows) {
    for (let h = 0; h < HOURS_PER_WEEK; h++) {
      const sym = row.cells[h];
      if (!sym) continue;
      total[h]++;
      if (sym === 'ч') chat[h]++;
      else if (sym === '1') calls[h]++;
      else if (sym === 'с' || sym === 'у') service[h]++;
    }
  }

  return { total, chat, calls, service };
}

function getDailyTotals(summary: { total: number[] }) {
  return Array.from({ length: DAYS_PER_WEEK }, (_, d) => {
    const offset = d * HOURS_PER_DAY;
    let count = 0;
    for (let h = 0; h < HOURS_PER_DAY; h++) {
      count += summary.total[offset + h];
    }
    return count;
  });
}

// ── Constraint lookup ──
type ConstraintSet = Set<string>;
const cKey = (empId: number, day: number, hour: number) => `${empId}:${day}:${hour}`;

function buildConstraintSet(constraints: WeeklyHourConstraintDto[]): ConstraintSet {
  const s = new Set<string>();
  for (const c of constraints) {
    s.add(cKey(c.employeeId, c.dayOfWeek, c.hour));
  }
  return s;
}

// ── Penalty / wish comparison ──
interface PenaltyInfo {
  totalPenalty: number;
  employeePenalties: { name: string; penalty: number; whiteViolations: number; blueViolations: number }[];
  dayPenalties: { dayLabel: string; penalty: number; weekIndex: number; dayInWeek: number }[];
  totalWhiteViolations: number;
  totalBlueViolations: number;
  totalScheduledHours: number;
  wishFulfillmentPct: number;
}

function computePenalties(
  employees: EmployeeListDto[],
  skeletonData: SkeletonTemplateDto,
  wishData: WishScheduleDto | null,
  constraintSet: ConstraintSet,
  dayInfosPerWeek: DayInfo[][],
  mode: PenaltyMode,
): PenaltyInfo {
  const empty: PenaltyInfo = {
    totalPenalty: 0,
    employeePenalties: [],
    dayPenalties: [],
    totalWhiteViolations: 0,
    totalBlueViolations: 0,
    totalScheduledHours: 0,
    wishFulfillmentPct: 100,
  };
  if (!wishData) return empty;

  const wishMap = new Map<string, { canWork: boolean[]; wantsToWork: boolean[] }>();
  for (const we of wishData.employees) {
    wishMap.set(we.name, { canWork: we.canWork, wantsToWork: we.wantsToWork });
  }

  // Employee ID lookup
  const empIdMap = new Map<string, number>();
  for (const e of employees) {
    empIdMap.set(`${e.firstName} ${e.lastName}`, e.id);
  }

  const empPenalties: PenaltyInfo['employeePenalties'] = [];
  const dayPen = new Array(WEEKS_COUNT * DAYS_PER_WEEK).fill(0);

  let totalPenalty = 0;
  let totalWhiteViolations = 0;
  let totalBlueViolations = 0;
  let totalScheduledHours = 0;
  let totalWishMatch = 0;
  let totalWishCheckable = 0;

  for (let empIdx = 0; empIdx < employees.length; empIdx++) {
    const emp = employees[empIdx];
    const empName = `${emp.firstName} ${emp.lastName}`;
    const empId = empIdMap.get(empName);
    const wish = wishMap.get(empName);
    let empPen = 0;
    let empWhite = 0;
    let empBlue = 0;

    for (let wi = 0; wi < WEEKS_COUNT && wi < skeletonData.weeks.length; wi++) {
      const week = skeletonData.weeks[wi];
      const row = week.rows[empIdx % week.rows.length];

      for (let d = 0; d < DAYS_PER_WEEK; d++) {
        for (let hour = 0; hour < HOURS_PER_DAY; hour++) {
          const cellIdx = d * HOURS_PER_DAY + hour;
          const sym = row?.cells[cellIdx] ?? null;
          const isWorking = sym !== null;

          if (isWorking) totalScheduledHours++;

          // Skip cells with Required/Blocked constraints
          if (empId && constraintSet.has(cKey(empId, d, hour))) continue;

          if (wish && isWorking) {
            const wishIdx = d * wishData.hoursPerDay + hour;
            const canWork = wish.canWork[wishIdx] ?? false;
            const wantsToWork = wish.wantsToWork[wishIdx] ?? false;

            totalWishCheckable++;

            if (wantsToWork) {
              // Working in desired hour — no penalty, perfect match
              totalWishMatch++;
            } else if (canWork) {
              // Working in blue (can but doesn't want) — penalty only in ideal mode
              if (mode === 'ideal') {
                empPen += 1;
                empBlue++;
                dayPen[wi * DAYS_PER_WEEK + d] += 1;
              }
              totalWishMatch++; // still counts as acceptable in strict mode
            } else {
              // Working in white (neither can nor wants) — always penalize
              empPen += 3;
              empWhite++;
              dayPen[wi * DAYS_PER_WEEK + d] += 3;
            }
          }
        }
      }
    }

    totalPenalty += empPen;
    totalWhiteViolations += empWhite;
    totalBlueViolations += empBlue;
    empPenalties.push({ name: empName, penalty: empPen, whiteViolations: empWhite, blueViolations: empBlue });
  }

  const dayPenalties: PenaltyInfo['dayPenalties'] = [];
  for (let wi = 0; wi < WEEKS_COUNT; wi++) {
    const dis = dayInfosPerWeek[wi];
    if (!dis) continue;
    for (let d = 0; d < DAYS_PER_WEEK; d++) {
      const pen = dayPen[wi * DAYS_PER_WEEK + d];
      if (pen > 0) {
        dayPenalties.push({
          dayLabel: `${dis[d].dateStr} ${dis[d].dayName}`,
          penalty: pen,
          weekIndex: wi,
          dayInWeek: d,
        });
      }
    }
  }
  dayPenalties.sort((a, b) => b.penalty - a.penalty);
  empPenalties.sort((a, b) => b.penalty - a.penalty);

  const wishFulfillmentPct = totalWishCheckable > 0
    ? Math.round((totalWishMatch / totalWishCheckable) * 100)
    : 100;

  return {
    totalPenalty: Math.round(totalPenalty * 10) / 10,
    employeePenalties: empPenalties,
    dayPenalties,
    totalWhiteViolations,
    totalBlueViolations,
    totalScheduledHours,
    wishFulfillmentPct,
  };
}

export default function SchedulePage() {
  const [skeletonData, setSkeletonData] = useState<SkeletonTemplateDto | null>(null);
  const [wishData, setWishData] = useState<WishScheduleDto | null>(null);
  const [constraints, setConstraints] = useState<WeeklyHourConstraintDto[]>([]);
  const [employees, setEmployees] = useState<EmployeeListDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [penaltyMode, setPenaltyMode] = useState<PenaltyMode>('strict');
  const [solverResult, setSolverResult] = useState<SolverResultDto | null>(null);
  const [solverRuns, setSolverRuns] = useState<SolverRunListDto[]>([]);
  const [solving, setSolving] = useState(false);
  const [showLogs, setShowLogs] = useState(false);
  const [showHistory, setShowHistory] = useState(false);
  const [showStats, setShowStats] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [exportMsg, setExportMsg] = useState<string | null>(null);

  const now = new Date();
  const nextMonth = new Date(now.getFullYear(), now.getMonth() + 1, 1);
  const [selectedYear, setSelectedYear] = useState(nextMonth.getFullYear());
  const [selectedMonth, setSelectedMonth] = useState(nextMonth.getMonth());

  const refreshHistory = useCallback(async () => {
    try {
      const runs = await solverApi.listRuns();
      setSolverRuns(runs);
    } catch { /* ignore */ }
  }, []);

  useEffect(() => {
    Promise.all([
      sheetsApi.getSkeletonTemplate(),
      sheetsApi.getWishSchedule(),
      weeklyConstraintsApi.getAll(),
      employeesApi.getAll(true),
    ])
      .then(([skel, wish, constr, emps]) => {
        setSkeletonData(skel);
        setWishData(wish);
        setConstraints(constr);
        setEmployees(emps);
      })
      .catch(err => setError(err?.response?.data?.detail ?? 'Failed to load data'))
      .finally(() => setLoading(false));

    // Load last saved solver result
    solverApi.getLatest().then(result => {
      setSolverResult(result);
    }).catch(() => { /* no saved runs yet */ });

    refreshHistory();
  }, []); // eslint-disable-line react-hooks/exhaustive-deps

  const runSolver = useCallback(async () => {
    setSolving(true);
    setError(null);
    try {
      console.log('[Solver] Starting run...', { year: selectedYear, month: selectedMonth });
      const result = await solverApi.run({ year: selectedYear, month: selectedMonth });
      console.log('[Solver] Completed:', result.success, result.durationMs + 'ms');
      setSolverResult(result);
      setShowLogs(true);
      refreshHistory();
    } catch (err: any) {
      const msg = err?.response?.data?.detail
        ?? err?.response?.data?.title
        ?? err?.message
        ?? 'Solver failed (unknown error)';
      console.error('[Solver] Error:', err?.response?.status, msg, err);
      setError(`Ошибка солвера: ${msg}`);
    } finally {
      setSolving(false);
    }
  }, [selectedYear, selectedMonth, refreshHistory]);

  const loadRun = useCallback(async (id: number) => {
    try {
      const result = await solverApi.getRun(id);
      setSolverResult(result);
      setShowHistory(false);
    } catch (err: any) {
      setError('Не удалось загрузить запуск');
    }
  }, []);

  const deleteRun = useCallback(async (id: number) => {
    try {
      await solverApi.deleteRun(id);
      refreshHistory();
    } catch { /* ignore */ }
  }, [refreshHistory]);

  const exportToSheets = useCallback(async () => {
    if (!solverResult || !solverResult.success) return;
    setExporting(true);
    setExportMsg(null);
    try {
      const req: ExportScheduleRequest = {
        year: selectedYear,
        month: selectedMonth,
        weeks: solverResult.weeks.map(sw => ({
          rows: sw.rows.map(r => ({
            employeeName: r.employeeName,
            cells: r.cells,
          })),
        })),
      };
      const res = await sheetsApi.exportSchedule(req);
      setExportMsg(res.message);
    } catch (err: any) {
      const msg = err?.response?.data?.detail ?? err?.response?.data?.error ?? err?.message ?? 'Export failed';
      setExportMsg(`Ошибка: ${msg}`);
    } finally {
      setExporting(false);
    }
  }, [solverResult, selectedYear, selectedMonth]);

  const constraintSet = useMemo(() => buildConstraintSet(constraints), [constraints]);

  const weekRanges = useMemo(
    () => getWeekRanges(selectedYear, selectedMonth),
    [selectedYear, selectedMonth]
  );

  const dayInfosPerWeek = useMemo(
    () => weekRanges.map(r => buildWeekDayInfos(r, selectedMonth)),
    [weekRanges, selectedMonth]
  );

  // Build unified week data: either from solver result or skeleton
  const hasSolver = solverResult !== null && solverResult.success;

  // Compute summaries from the active data source
  const weekSummaries = useMemo(() => {
    if (hasSolver && solverResult) {
      // Build SkeletonWeek-like structures from solver result for summary computation
      return solverResult.weeks.map(sw => {
        const fakeWeek: SkeletonWeek = {
          weekIndex: sw.weekIndex,
          rows: sw.rows.map(r => ({ cells: r.cells })),
        };
        const s = computeWeekSummary(fakeWeek);
        return { ...s, dailyTotals: getDailyTotals(s) };
      });
    }
    if (!skeletonData) return [];
    return skeletonData.weeks.map(w => {
      const s = computeWeekSummary(w);
      return { ...s, dailyTotals: getDailyTotals(s) };
    });
  }, [skeletonData, solverResult, hasSolver]);

  // Build wish map + empId map once for cell-level violation checks
  const wishMap = useMemo(() => {
    if (!wishData) return null;
    const m = new Map<string, { canWork: boolean[]; wantsToWork: boolean[] }>();
    for (const we of wishData.employees) {
      m.set(we.name, { canWork: we.canWork, wantsToWork: we.wantsToWork });
    }
    return m;
  }, [wishData]);

  const empIdMap = useMemo(() => {
    const m = new Map<string, number>();
    for (const e of employees) m.set(`${e.firstName} ${e.lastName}`, e.id);
    return m;
  }, [employees]);

  // Build per-week row data: { empName, cells }[] — only from solver result
  const weekRowData = useMemo(() => {
    if (hasSolver && solverResult) {
      return solverResult.weeks.map(sw =>
        sw.rows.map(r => ({ empName: r.employeeName, cells: r.cells }))
      );
    }
    return [];
  }, [solverResult, hasSolver]);

  if (loading) return <div className="p-8 text-gray-400">Loading schedule...</div>;
  if (error && !skeletonData) return <div className="p-8"><div className="p-4 bg-red-50 text-red-700 rounded-lg">{error}</div></div>;
  if (!skeletonData || skeletonData.weeks.length === 0) return <div className="p-8 text-gray-400">No data found</div>;

  const hoursPerDay = wishData?.hoursPerDay ?? 24;

  return (
    <div className="p-8">
      <div className="flex items-center justify-between mb-6">
        <div>
          <h1 className="text-2xl font-bold text-gray-900">
            Schedule
            {hasSolver && (
              <span className="ml-3 text-sm font-medium text-green-600 bg-green-50 px-2 py-0.5 rounded-full">
                Solver ✓ {solverResult!.durationMs}ms
              </span>
            )}
          </h1>
          <p className="text-sm text-gray-500 mt-1">
            {employees.length} employees × 6 weeks
            {hasSolver && ` · ${solverResult!.unfilledShifts} незаполненных из ${solverResult!.totalShifts}`}
          </p>
        </div>

        <div className="flex items-center gap-3">
          {/* Solver button */}
          <button
            onClick={runSolver}
            disabled={solving}
            className={`px-4 py-1.5 rounded-lg text-sm font-medium transition-colors ${
              solving
                ? 'bg-gray-300 text-gray-500 cursor-wait'
                : 'bg-indigo-600 text-white hover:bg-indigo-700'
            }`}
          >
            {solving ? 'Решаем...' : hasSolver ? 'Перезапустить' : 'Запустить солвер'}
          </button>

          {/* Export button */}
          {hasSolver && (
            <button
              onClick={exportToSheets}
              disabled={exporting}
              className={`px-4 py-1.5 rounded-lg text-sm font-medium transition-colors ${
                exporting
                  ? 'bg-gray-300 text-gray-500 cursor-wait'
                  : 'bg-emerald-600 text-white hover:bg-emerald-700'
              }`}
            >
              {exporting ? 'Экспорт...' : 'Экспорт в Google Sheets'}
            </button>
          )}

          {/* History button */}
          {solverRuns.length > 0 && (
            <button
              onClick={() => setShowHistory(v => !v)}
              className={`px-3 py-1.5 rounded-lg text-sm font-medium transition-colors ${
                showHistory ? 'bg-gray-800 text-white' : 'bg-gray-100 text-gray-600 hover:bg-gray-200'
              }`}
            >
              История ({solverRuns.length})
            </button>
          )}

          {/* Penalty mode toggle */}
          <div className="flex items-center bg-gray-100 rounded-lg p-0.5">
            <button
              onClick={() => setPenaltyMode('strict')}
              className={`px-3 py-1.5 rounded-md text-xs font-medium transition-colors ${
                penaltyMode === 'strict' ? 'bg-white text-gray-900 shadow-sm' : 'text-gray-500 hover:text-gray-700'
              }`}
            >
              Строгий
            </button>
            <button
              onClick={() => setPenaltyMode('ideal')}
              className={`px-3 py-1.5 rounded-md text-xs font-medium transition-colors ${
                penaltyMode === 'ideal' ? 'bg-white text-gray-900 shadow-sm' : 'text-gray-500 hover:text-gray-700'
              }`}
            >
              Идеальный
            </button>
          </div>

          <select
            value={selectedMonth}
            onChange={e => setSelectedMonth(Number(e.target.value))}
            className="px-3 py-1.5 rounded-lg border border-gray-300 text-sm"
          >
            {MONTH_NAMES.map((name, i) => (
              <option key={i} value={i}>{name}</option>
            ))}
          </select>
          <select
            value={selectedYear}
            onChange={e => setSelectedYear(Number(e.target.value))}
            className="px-3 py-1.5 rounded-lg border border-gray-300 text-sm"
          >
            {[2025, 2026, 2027].map(y => (
              <option key={y} value={y}>{y}</option>
            ))}
          </select>
        </div>
      </div>

      {/* Error banner */}
      {error && <div className="mb-4 p-3 bg-red-50 text-red-700 rounded-lg text-sm">{error}</div>}

      {/* Export message */}
      {exportMsg && (
        <div className={`mb-4 p-3 rounded-lg text-sm flex items-center justify-between ${
          exportMsg.startsWith('Ошибка') ? 'bg-red-50 text-red-700' : 'bg-emerald-50 text-emerald-700'
        }`}>
          <span>{exportMsg}</span>
          <button onClick={() => setExportMsg(null)} className="ml-2 text-gray-400 hover:text-gray-600">&times;</button>
        </div>
      )}

      {/* History panel */}
      {showHistory && solverRuns.length > 0 && (
        <div className="mb-5 bg-white rounded-xl shadow-sm border border-gray-200 p-4">
          <div className="text-xs font-semibold text-gray-500 mb-3">История запусков солвера</div>
          <div className="space-y-1 max-h-48 overflow-auto">
            {solverRuns.map(run => (
              <div key={run.id} className="flex items-center justify-between text-xs py-1.5 px-2 rounded hover:bg-gray-50 group">
                <div className="flex items-center gap-3">
                  <span className={`w-2 h-2 rounded-full ${run.success ? 'bg-green-500' : 'bg-red-500'}`} />
                  <span className="text-gray-700 font-medium">
                    {MONTH_NAMES[run.month]} {run.year}
                  </span>
                  <span className="text-gray-400">
                    {new Date(run.createdAt).toLocaleString('ru-RU', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })}
                  </span>
                  <span className="text-gray-400">{run.durationMs}ms</span>
                  <span className="text-gray-400">штраф: {run.totalPenalty}</span>
                  {run.unfilledShifts > 0 && (
                    <span className="text-amber-500">{run.unfilledShifts} незаполн.</span>
                  )}
                </div>
                <div className="flex items-center gap-2 opacity-0 group-hover:opacity-100 transition-opacity">
                  <button
                    onClick={() => loadRun(run.id)}
                    className="px-2 py-0.5 bg-indigo-50 text-indigo-600 rounded hover:bg-indigo-100"
                  >
                    Загрузить
                  </button>
                  <button
                    onClick={() => deleteRun(run.id)}
                    className="px-2 py-0.5 bg-red-50 text-red-600 rounded hover:bg-red-100"
                  >
                    Удалить
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Solver failure banner (when result received but success=false) */}
      {solverResult && !solverResult.success && (
        <div className="mb-4 p-3 bg-amber-50 border border-amber-200 text-amber-800 rounded-lg text-sm">
          <div className="font-medium">Солвер не нашёл решение ({solverResult.durationMs}ms)</div>
          <div className="text-xs mt-1">
            {solverResult.logs.filter(l => l.level === 'Error').map(l => l.message).join(' · ') || 'Проверьте логи ниже.'}
          </div>
          <button onClick={() => setShowLogs(v => !v)} className="text-xs mt-1 text-amber-600 hover:text-amber-800 underline">
            {showLogs ? 'Скрыть логи' : 'Показать логи'}
          </button>
        </div>
      )}

      {/* Solver Stats Panel */}
      {hasSolver && solverResult && (
        <div className="grid grid-cols-4 gap-4 mb-5">
          <div className="bg-white rounded-xl shadow-sm border border-gray-200 p-4">
            <div className="text-xs text-gray-500 mb-1">Штрафные баллы (solver)</div>
            <div className="text-2xl font-bold text-gray-900">{solverResult.totalPenalty}</div>
            <div className="text-xs text-gray-400 mt-1">
              {solverResult.unfilledShifts > 0
                ? `${solverResult.unfilledShifts} незаполненных смен`
                : 'Все смены заполнены'}
            </div>
          </div>
          <div className="bg-white rounded-xl shadow-sm border border-gray-200 p-4">
            <div className="text-xs text-gray-500 mb-1">Выполнение пожеланий</div>
            <div className={`text-2xl font-bold ${solverResult.wishFulfillmentPct >= 80 ? 'text-green-600' : solverResult.wishFulfillmentPct >= 60 ? 'text-amber-600' : 'text-red-600'}`}>
              {solverResult.wishFulfillmentPct}%
            </div>
            <div className="text-xs text-gray-400 mt-1">{solverResult.totalShifts} смен</div>
          </div>
          <div className="bg-white rounded-xl shadow-sm border border-gray-200 p-4">
            <div className="text-xs text-gray-500 mb-1 flex justify-between">
              <span>Статистика сотрудников</span>
              <button onClick={() => setShowStats(v => !v)} className="text-indigo-500 hover:text-indigo-700">
                {showStats ? 'Свернуть' : 'Развернуть'}
              </button>
            </div>
            <div className="space-y-0.5 mt-1">
              {solverResult.employeeStats.filter(e => e.totalPenalty > 0).slice(0, 3).map((es, i) => (
                <div key={i} className="text-[11px] flex justify-between">
                  <span className="text-gray-600 truncate mr-2">{es.name}</span>
                  <span className="text-red-600 font-medium">{es.totalPenalty} балл. · {es.whiteCount}⬜ {es.blueCount}🟦</span>
                </div>
              ))}
              {solverResult.employeeStats.filter(e => e.totalPenalty > 0).length === 0 && <div className="text-[11px] text-gray-400">Нет нарушений</div>}
            </div>
          </div>
          <div className="bg-white rounded-xl shadow-sm border border-gray-200 p-4">
            <div className="text-xs text-gray-500 mb-1 flex justify-between">
              <span>Лог солвера</span>
              <button onClick={() => setShowLogs(v => !v)} className="text-indigo-500 hover:text-indigo-700">
                {showLogs ? 'Скрыть' : 'Показать'}
              </button>
            </div>
            <div className="text-xs text-gray-400 mt-1">
              {solverResult.logs.filter(l => l.level === 'Warning').length} предупреждений ·{' '}
              {solverResult.logs.filter(l => l.level === 'Error').length} ошибок
            </div>
          </div>
        </div>
      )}

      {/* Solver logs panel (shown for both success and failure) */}
      {solverResult && showLogs && (
        <div className="mb-5 bg-gray-900 rounded-xl p-4 max-h-64 overflow-auto text-xs font-mono">
          {solverResult.logs.map((log, i) => (
            <div key={i} className={`py-0.5 ${
              log.level === 'Error' ? 'text-red-400' :
              log.level === 'Warning' ? 'text-amber-400' : 'text-gray-400'
            }`}>
              <span className="text-gray-600">[{log.category}]</span> {log.message}
            </div>
          ))}
        </div>
      )}

      {/* Expandable employee stats table */}
      {solverResult && showStats && (
        <div className="mb-5 bg-white rounded-xl shadow-sm border border-gray-200 p-4 max-h-96 overflow-auto">
          <div className="text-xs font-semibold text-gray-500 mb-2">Статистика по всем сотрудникам</div>
          <table className="w-full text-xs">
            <thead>
              <tr className="text-left text-gray-400 border-b border-gray-100">
                <th className="py-1 pr-2">Сотрудник</th>
                <th className="py-1 px-1 text-right">Смен</th>
                <th className="py-1 px-1 text-right">Часы/мес</th>
                <th className="py-1 px-1 text-right">Дн/нед</th>
                <th className="py-1 px-1 text-right">Цель</th>
                <th className="py-1 px-1 text-right">⬜ белых</th>
                <th className="py-1 px-1 text-right">🟦 синих</th>
                <th className="py-1 px-1 text-right">Штраф</th>
              </tr>
            </thead>
            <tbody>
              {solverResult.employeeStats.map((es, i) => (
                <tr key={i} className={`border-b border-gray-50 ${es.totalPenalty > 0 ? '' : 'text-gray-500'}`}>
                  <td className="py-1 pr-2 font-medium text-gray-700">{es.name}</td>
                  <td className="py-1 px-1 text-right">{es.assignedShifts}</td>
                  <td className="py-1 px-1 text-right font-medium">{es.monthlyHours}</td>
                  <td className="py-1 px-1 text-right">{es.workDaysPerWeekAvg}</td>
                  <td className="py-1 px-1 text-right text-gray-400">{es.targetDaysPerWeek}</td>
                  <td className="py-1 px-1 text-right">{es.whiteCount > 0 ? <span className="text-red-500 font-medium">{es.whiteCount}</span> : <span className="text-gray-300">0</span>}</td>
                  <td className="py-1 px-1 text-right">{es.blueCount > 0 ? <span className="text-blue-500 font-medium">{es.blueCount}</span> : <span className="text-gray-300">0</span>}</td>
                  <td className="py-1 px-1 text-right">{es.totalPenalty > 0 ? <span className="text-red-600 font-bold">{es.totalPenalty}</span> : <span className="text-gray-300">0</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {/* Monthly hours per employee (solver only) */}
      {hasSolver && solverResult && (
        <div className="mb-5 bg-white rounded-xl shadow-sm border border-gray-200 p-4">
          <div className="text-xs font-semibold text-gray-500 mb-2">
            Рабочие часы за {MONTH_NAMES[selectedMonth]} (только дни месяца)
          </div>
          <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-x-4 gap-y-1">
            {[...solverResult.employeeStats]
              .sort((a, b) => b.monthlyHours - a.monthlyHours)
              .map((es, i) => (
              <div key={i} className="flex justify-between text-[11px]">
                <span className="text-gray-600 truncate mr-2">{es.name}</span>
                <span className={`font-bold ${es.monthlyHours >= 160 && es.monthlyHours <= 176 ? 'text-green-600' : 'text-red-600'}`}>
                  {es.monthlyHours}
                </span>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Empty state: no solver result loaded */}
      {!hasSolver && !solving && (
        <div className="mb-6 p-8 bg-gray-50 rounded-xl border border-dashed border-gray-300 text-center">
          <div className="text-gray-400 text-sm">Нет построенного графика</div>
          <div className="text-gray-400 text-xs mt-1">Нажмите «Запустить солвер» для генерации расписания</div>
        </div>
      )}

      {/* Legend */}
      <div className="flex items-center gap-4 mb-4 text-xs flex-wrap">
        <div className="flex items-center gap-1.5">
          <span className="w-4 h-4 rounded bg-amber-300"></span>
          <span className="text-gray-600">Чат (ч)</span>
        </div>
        <div className="flex items-center gap-1.5">
          <span className="w-4 h-4 rounded bg-emerald-300"></span>
          <span className="text-gray-600">Звонки (1)</span>
        </div>
        <div className="flex items-center gap-1.5">
          <span className="w-4 h-4 rounded bg-red-300"></span>
          <span className="text-gray-600">Сервисная (с)</span>
        </div>
        <div className="flex items-center gap-1.5">
          <span className="w-4 h-4 rounded bg-red-400"></span>
          <span className="text-gray-600">Универсальная (у)</span>
        </div>
        <div className="flex items-center gap-1.5">
          <span className="w-4 h-4 rounded bg-blue-50 border border-blue-200"></span>
          <span className="text-gray-600">Другой месяц</span>
        </div>
        <div className="flex items-center gap-1.5">
          <span className="w-4 h-4 rounded bg-amber-300 animate-blink-medium"></span>
          <span className="text-gray-600">Белое нарушение (3 балла)</span>
        </div>
        {penaltyMode === 'ideal' && (
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-amber-300 animate-blink-slow"></span>
            <span className="text-gray-600">Синее нарушение (1 балл)</span>
          </div>
        )}
      </div>

      <div className="text-[10px] text-gray-400 mb-2">
        {penaltyMode === 'strict'
          ? 'Строгий режим: штрафы только за работу в белых ячейках (3 балла)'
          : 'Идеальный режим: белые ячейки (3 балла) + синие ячейки (1 балл)'}
      </div>

      {/* Single shared horizontal scroll container for all 6 weeks */}
      <div className="bg-white rounded-xl shadow-sm border border-gray-200 overflow-auto max-h-[calc(100vh-420px)]">
        {weekRowData.map((rows, wi) => {
          const dayInfos = dayInfosPerWeek[wi];
          const summary = weekSummaries[wi];

          return (
            <div key={wi}>
              <table className="border-collapse select-none" style={{ minWidth: `${140 + 34 + HOURS_PER_WEEK * 17}px` }}>
                <thead>
                  {/* Day headers */}
                  <tr className="bg-gray-50">
                    <th className="sticky left-0 z-30 bg-gray-50 min-w-[140px] w-[140px] px-3 py-1 text-left text-[10px] font-semibold text-gray-500 border-b border-r border-gray-200">
                      Неделя {wi + 1}
                    </th>
                    <th className="bg-gray-50 w-[34px] min-w-[34px] px-0 py-1 text-center text-[8px] font-semibold text-gray-500 border-b border-r border-gray-200">
                      Ч
                    </th>
                    {dayInfos.map((di, idx) => (
                      <th
                        key={idx}
                        colSpan={HOURS_PER_DAY}
                        className={`px-1 py-1 text-center text-[10px] font-semibold border-b border-gray-200 whitespace-nowrap ${
                          di.isOtherMonth ? 'text-gray-300 bg-blue-50/60' : 'text-gray-600'
                        } ${idx > 0 ? 'border-l-2 border-l-gray-300' : ''}`}
                      >
                        {summary?.dailyTotals[di.dayInWeek] ?? 0} - {di.dateStr} {di.dayName}
                      </th>
                    ))}
                  </tr>

                  {/* Hour numbers */}
                  <tr className="bg-gray-50">
                    <th className="sticky left-0 z-30 bg-gray-50 min-w-[140px] w-[140px] px-3 py-1 border-b border-r border-gray-200"></th>
                    <th className="bg-gray-50 w-[34px] min-w-[34px] px-0 py-1 border-b border-r border-gray-200"></th>
                    {Array.from({ length: HOURS_PER_WEEK }, (_, h) => {
                      const hour = h % HOURS_PER_DAY;
                      const isDayBorder = hour === 0 && h > 0;
                      return (
                        <th
                          key={h}
                          className={`px-0 py-1 text-center text-[8px] font-normal border-b border-gray-200 w-[17px] min-w-[17px] ${
                            isDayBorder ? 'border-l-2 border-l-gray-300' : ''
                          } text-gray-400`}
                        >
                          {hour}
                        </th>
                      );
                    })}
                  </tr>

                  {/* Station summary rows: Чат, Звонки, Серв/Унив */}
                  {(['chat', 'calls', 'service'] as const).map(type => {
                    const labels = { chat: 'Чат', calls: 'Звонки', service: 'Серв/Унив' };
                    const colors = {
                      chat: 'text-amber-700 bg-amber-50',
                      calls: 'text-emerald-700 bg-emerald-50',
                      service: 'text-red-700 bg-red-50',
                    };
                    return (
                      <tr key={type} className={colors[type]}>
                        <td className={`sticky left-0 z-10 min-w-[140px] w-[140px] px-3 py-0.5 text-[10px] font-medium border-r border-gray-200 whitespace-nowrap ${colors[type]}`}>
                          {labels[type]}
                        </td>
                        <td className={`w-[34px] min-w-[34px] border-r border-gray-200 ${colors[type]}`}></td>
                        {Array.from({ length: HOURS_PER_WEEK }, (_, h) => {
                          const hour = h % HOURS_PER_DAY;
                          const val = summary?.[type]?.[h] ?? 0;
                          const isDayBorder = hour === 0 && h > 0;
                          return (
                            <td
                              key={h}
                              className={`p-0 text-center ${isDayBorder ? 'border-l-2 border-l-gray-300' : ''}`}
                            >
                              <div className="w-[17px] h-[16px] border-r border-b border-gray-100 text-[8px] leading-[16px]">
                                {val > 0 ? val : ''}
                              </div>
                            </td>
                          );
                        })}
                      </tr>
                    );
                  })}
                </thead>

                <tbody>
                  {rows.map((rowData, empIdx) => {
                    const empName = rowData.empName;
                    const wish = wishMap?.get(empName);
                    const empId = empIdMap.get(empName);
                    const weeklyHours = rowData.cells.filter(c => c !== null && c !== undefined).length;

                    return (
                      <tr key={`${wi}-${empIdx}`} className={empIdx % 2 === 0 ? 'bg-white' : 'bg-gray-50/50'}>
                        <td className={`sticky left-0 z-10 min-w-[140px] w-[140px] px-3 py-1 text-[11px] font-medium text-gray-700 border-r border-gray-200 whitespace-nowrap ${
                          empIdx % 2 === 0 ? 'bg-white' : 'bg-gray-50'
                        }`}>
                          {empName}
                        </td>
                        <td className={`w-[34px] min-w-[34px] text-center text-[9px] font-bold border-r border-gray-200 ${
                          weeklyHours === 40 ? 'bg-green-100 text-green-700' : weeklyHours === 0 ? 'bg-white text-gray-300' : 'bg-red-100 text-red-700'
                        }`}>
                          {weeklyHours > 0 ? weeklyHours : ''}
                        </td>
                        {Array.from({ length: HOURS_PER_WEEK }, (_, h) => {
                          const hour = h % HOURS_PER_DAY;
                          const d = Math.floor(h / HOURS_PER_DAY);
                          const sym = rowData.cells[h] ?? null;
                          const isDayBorder = hour === 0 && h > 0;
                          const di = dayInfos[d];
                          const isWorking = sym !== null;

                          // Determine wish violation (skip constrained cells)
                          let blinkClass = '';
                          let violationLabel = '';
                          const isConstrained = empId ? constraintSet.has(cKey(empId, d, hour)) : false;

                          if (wish && isWorking && !isConstrained) {
                            const wishIdx = d * hoursPerDay + hour;
                            const canWork = wish.canWork[wishIdx] ?? false;
                            const wantsToWork = wish.wantsToWork[wishIdx] ?? false;
                            if (!canWork && !wantsToWork) {
                              blinkClass = 'animate-blink-medium';
                              violationLabel = ' ⚠ белое нарушение (3 балла)';
                            } else if (canWork && !wantsToWork && penaltyMode === 'ideal') {
                              blinkClass = 'animate-blink-slow';
                              violationLabel = ' ⚠ синее нарушение (1 балл)';
                            }
                          }

                          return (
                            <td
                              key={h}
                              className={`p-0 ${isDayBorder ? 'border-l-2 border-l-gray-300' : ''}`}
                            >
                              <div
                                className={`w-[17px] h-[22px] border-r border-b border-gray-100 flex items-center justify-center text-[7px] font-bold text-white/80 ${cellColor(sym)} ${di?.isOtherMonth && !sym ? 'bg-blue-50' : ''} ${blinkClass}`}
                                title={`${empName} — ${di?.dateStr ?? ''} ${di?.dayName ?? ''} ${hour}:00 — ${cellLabel(sym) || 'свободно'}${violationLabel}`}
                              >
                                {sym || ''}
                              </div>
                            </td>
                          );
                        })}
                      </tr>
                    );
                  })}
                </tbody>
              </table>

              {/* Spacer between weeks */}
              {wi < weekRowData.length - 1 && (
                <div className="h-3 bg-gray-100 border-t border-b border-gray-200"></div>
              )}
            </div>
          );
        })}
      </div>
    </div>
  );
}
