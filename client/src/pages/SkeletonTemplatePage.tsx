import { useEffect, useState, useMemo } from 'react';
import { sheetsApi, employeesApi } from '../services/api';
import type { SkeletonTemplateDto, SkeletonWeek, EmployeeListDto, VacationScheduleDto } from '../types';
import { ChevronDown, ChevronRight, Calculator, Users, CalendarDays, TrendingUp, TrendingDown, Minus } from 'lucide-react';

const DAY_NAMES = ['Пн', 'Вт', 'Ср', 'Чт', 'Пт', 'Сб', 'Вс'];
const HOURS_PER_DAY = 24;
const DAYS_PER_WEEK = 7;
const TOTAL_HOURS = HOURS_PER_DAY * DAYS_PER_WEEK;

const MONTH_NAMES = [
  'Январь', 'Февраль', 'Март', 'Апрель', 'Май', 'Июнь',
  'Июль', 'Август', 'Сентябрь', 'Октябрь', 'Ноябрь', 'Декабрь',
];

// Cell color by symbol
const cellColor = (sym: string | null): string => {
  if (!sym) return 'bg-white';
  switch (sym) {
    case 'ч': return 'bg-amber-300';   // chat = yellow
    case '1': return 'bg-emerald-300'; // calls = green
    case 'с': return 'bg-red-300';     // service = red
    case 'у': return 'bg-red-400';     // universal = darker red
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

// Find the first Monday on or before a given date
function getMonday(d: Date): Date {
  const copy = new Date(d);
  const day = copy.getDay(); // 0=Sun, 1=Mon, ..., 6=Sat
  const diff = day === 0 ? 6 : day - 1;
  copy.setDate(copy.getDate() - diff);
  return copy;
}

// Calculate 6 week date ranges for a given month/year
function getWeekRanges(year: number, month: number): { start: Date; end: Date }[] {
  // Start from the Monday of or before the 1st of the month
  const firstDay = new Date(year, month, 1);
  let monday = getMonday(firstDay);

  const ranges: { start: Date; end: Date }[] = [];
  for (let i = 0; i < 6; i++) {
    const start = new Date(monday);
    const end = new Date(monday);
    end.setDate(end.getDate() + 6);
    ranges.push({ start, end });
    monday.setDate(monday.getDate() + 7);
  }
  return ranges;
}

function formatDate(d: Date): string {
  return `${d.getDate()}.${String(d.getMonth() + 1).padStart(2, '0')}`;
}

// Compute summary stats for a week
function computeSummary(week: SkeletonWeek) {
  const total = new Array(TOTAL_HOURS).fill(0);
  const chat = new Array(TOTAL_HOURS).fill(0);
  const calls = new Array(TOTAL_HOURS).fill(0);
  const service = new Array(TOTAL_HOURS).fill(0);

  for (const row of week.rows) {
    for (let h = 0; h < TOTAL_HOURS; h++) {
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

export default function SkeletonTemplatePage() {
  const [data, setData] = useState<SkeletonTemplateDto | null>(null);
  const [employees, setEmployees] = useState<EmployeeListDto[]>([]);
  const [vacations, setVacations] = useState<VacationScheduleDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [openWeek, setOpenWeek] = useState<number | null>(null);
  const [showCalc, setShowCalc] = useState(false);

  // Month selector: default to next month
  const now = new Date();
  const nextMonth = new Date(now.getFullYear(), now.getMonth() + 1, 1);
  const [selectedYear, setSelectedYear] = useState(nextMonth.getFullYear());
  const [selectedMonth, setSelectedMonth] = useState(nextMonth.getMonth()); // 0-indexed

  useEffect(() => {
    Promise.all([
      sheetsApi.getSkeletonTemplate(),
      employeesApi.getAll(true),
      sheetsApi.getVacations(),
    ])
      .then(([skel, emps, vac]) => { setData(skel); setEmployees(emps); setVacations(vac); })
      .catch(err => setError(err?.response?.data?.detail ?? 'Failed to load data'))
      .finally(() => setLoading(false));
  }, []);

  const weekRanges = useMemo(
    () => getWeekRanges(selectedYear, selectedMonth),
    [selectedYear, selectedMonth]
  );

  if (loading) return <div className="p-8 text-gray-400">Loading skeleton template...</div>;
  if (error) return <div className="p-8"><div className="p-4 bg-red-50 text-red-700 rounded-lg">{error}</div></div>;
  if (!data || data.weeks.length === 0) return <div className="p-8 text-gray-400">No data found</div>;

  return (
    <div className="p-8">
      <div className="flex items-center justify-between mb-6">
        <div>
          <h1 className="text-2xl font-bold text-gray-900">Skeleton Template</h1>
          <p className="text-sm text-gray-500 mt-1">
            {data.employeesPerWeek} employees × 6 weeks — anonymized shift patterns
          </p>
        </div>

        {/* Month selector + calculator toggle */}
        <div className="flex items-center gap-3">
          <button
            onClick={() => setShowCalc(v => !v)}
            className={`flex items-center gap-1.5 px-3 py-1.5 rounded-lg border text-sm font-medium transition-colors ${
              showCalc
                ? 'bg-indigo-50 border-indigo-300 text-indigo-700'
                : 'border-gray-300 text-gray-600 hover:bg-gray-50'
            }`}
          >
            <Calculator size={14} />
            Калькулятор
          </button>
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

      {/* Legend */}
      <div className="flex items-center gap-4 mb-4 text-xs">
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
      </div>

      {/* Capacity Calculator */}
      {showCalc && data && (
        <CapacityCalculator
          skeleton={data}
          employees={employees}
          vacations={vacations}
          weekRanges={weekRanges}
          selectedYear={selectedYear}
          selectedMonth={selectedMonth}
        />
      )}

      {/* Week accordion */}
      <div className="space-y-2">
        {data.weeks.map((week, wi) => {
          const isOpen = openWeek === wi;
          const range = weekRanges[wi];
          const weekLabel = range
            ? `Неделя ${wi + 1}: ${formatDate(range.start)} – ${formatDate(range.end)}`
            : `Неделя ${wi + 1}`;

          return (
            <div key={wi} className="bg-white rounded-xl shadow-sm border border-gray-200 overflow-hidden">
              <button
                onClick={() => setOpenWeek(isOpen ? null : wi)}
                className="w-full flex items-center justify-between px-5 py-3 hover:bg-gray-50 transition-colors"
              >
                <span className="text-sm font-semibold text-gray-800">{weekLabel}</span>
                <div className="flex items-center gap-3">
                  {isOpen ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
                </div>
              </button>

              {isOpen && <WeekGrid week={week} weekRange={range} selectedMonth={selectedMonth} />}
            </div>
          );
        })}
      </div>
    </div>
  );
}

// ════════════════════════════════════════════════════════════════
// Capacity Calculator
// ════════════════════════════════════════════════════════════════

interface CapacityCalcProps {
  skeleton: SkeletonTemplateDto;
  employees: EmployeeListDto[];
  vacations: VacationScheduleDto | null;
  weekRanges: { start: Date; end: Date }[];
  selectedYear: number;
  selectedMonth: number; // 0-indexed
}

function CapacityCalculator({ skeleton, employees, vacations, weekRanges, selectedYear, selectedMonth }: CapacityCalcProps) {
  const targetMonth = selectedMonth; // 0-indexed
  const targetYear = selectedYear;

  // ── Classify employees ──
  const fullTime = employees.filter(e => !e.hasCustomShifts && e.targetDaysPerWeek >= 2);
  const reduced = employees.filter(e => !e.hasCustomShifts && e.targetDaysPerWeek === 1);
  const halfTime = employees.filter(e => e.hasCustomShifts);

  // ── Weekly hours per employee type ──
  const empWeeklyHours = (e: EmployeeListDto) =>
    e.hasCustomShifts ? 20 : e.targetDaysPerWeek * 10;

  const totalWeeklyHours = employees.reduce((sum, e) => sum + empWeeklyHours(e), 0);

  // ── Vacation hours per week: each calendar day = weeklyHours / 7 ──
  // So 7 days vacation = full weekly target (40h regular, 20h half-time, etc.)
  const vacDaysPerWeek = weekRanges.map(range => {
    let count = 0;
    if (!vacations) return 0;
    for (const emp of vacations.employees) {
      const dbEmp = employees.find(e => `${e.firstName} ${e.lastName}` === emp.name);
      if (!dbEmp) continue;
      const weeklyHrs = empWeeklyHours(dbEmp);
      const hoursPerCalDay = weeklyHrs / 7;
      for (const dateStr of emp.vacationDates) {
        const d = new Date(dateStr + 'T00:00:00');
        if (d >= range.start && d <= range.end) {
          count += hoursPerCalDay;
        }
      }
    }
    return Math.round(count);
  });

  const totalVacHours = vacDaysPerWeek.reduce((a, b) => a + b, 0);

  // ── Demand: hours from skeleton per week ──
  const demandPerWeek = skeleton.weeks.map(week => {
    let hours = 0;
    for (const row of week.rows) {
      for (const cell of row.cells) {
        if (cell !== null) hours++;
      }
    }
    return hours;
  });

  const totalDemand = demandPerWeek.reduce((a, b) => a + b, 0);

  // ── Days outside month per week ──
  const outsideDaysPerWeek = weekRanges.map(range => {
    let outside = 0;
    for (let d = 0; d < 7; d++) {
      const date = new Date(range.start);
      date.setDate(date.getDate() + d);
      if (date.getMonth() !== targetMonth || date.getFullYear() !== targetYear) outside++;
    }
    return outside;
  });

  const totalOutsideDays = outsideDaysPerWeek.reduce((a, b) => a + b, 0);

  // ── Supply per week (before vacations) ──
  const supplyPerWeek = weekRanges.map((_, wi) => totalWeeklyHours - vacDaysPerWeek[wi]);
  const totalSupply = totalWeeklyHours * 6 - totalVacHours;

  // ── Balance ──
  const balance = totalSupply - totalDemand;

  // ── Monthly hours estimate ──
  const inMonthDays = 7 * 6 - totalOutsideDays;
  const fullWeeksInMonth = Math.floor(inMonthDays / 7);
  const normalMonthlyTarget = fullWeeksInMonth * 40;

  return (
    <div className="mb-6 bg-white rounded-xl shadow-sm border border-gray-200 overflow-hidden">
      <div className="px-5 py-3 border-b border-gray-100 bg-gray-50">
        <h2 className="text-sm font-semibold text-gray-800 flex items-center gap-2">
          <Calculator size={16} className="text-indigo-500" />
          Калькулятор ресурсов — {MONTH_NAMES[selectedMonth]} {selectedYear}
        </h2>
      </div>

      <div className="p-5 grid grid-cols-3 gap-6">
        {/* ── Column 1: Supply ── */}
        <div>
          <h3 className="text-xs font-semibold text-gray-500 uppercase tracking-wide mb-3 flex items-center gap-1.5">
            <Users size={13} />
            Ресурс штата
          </h3>
          <div className="space-y-1.5 text-sm">
            <div className="flex justify-between">
              <span className="text-gray-600">Обычные ({fullTime.length} чел × {Math.round(fullTime.reduce((s, e) => s + e.targetDaysPerWeek, 0) / (fullTime.length || 1))} дн)</span>
              <span className="font-medium">{fullTime.reduce((s, e) => s + empWeeklyHours(e), 0)}ч/нед</span>
            </div>
            {reduced.length > 0 && (
              <div className="flex justify-between">
                <span className="text-gray-600">Сокращённые ({reduced.length} чел × 1 дн)</span>
                <span className="font-medium">{reduced.reduce((s, e) => s + empWeeklyHours(e), 0)}ч/нед</span>
              </div>
            )}
            {halfTime.length > 0 && (
              <div className="flex justify-between">
                <span className="text-gray-600">Полставки ({halfTime.length} чел)</span>
                <span className="font-medium">{halfTime.reduce((s, e) => s + empWeeklyHours(e), 0)}ч/нед</span>
              </div>
            )}
            <div className="border-t border-gray-200 pt-1.5 flex justify-between font-semibold">
              <span className="text-gray-700">Итого</span>
              <span>{totalWeeklyHours}ч/нед × 6 = {totalWeeklyHours * 6}ч</span>
            </div>
            {totalVacHours > 0 && (
              <div className="flex justify-between text-orange-600">
                <span>Отпуска</span>
                <span>−{totalVacHours}ч</span>
              </div>
            )}
            <div className="border-t border-gray-200 pt-1.5 flex justify-between font-bold text-indigo-700">
              <span>Скорректировано</span>
              <span>{totalSupply}ч</span>
            </div>
          </div>
        </div>

        {/* ── Column 2: Demand per week ── */}
        <div>
          <h3 className="text-xs font-semibold text-gray-500 uppercase tracking-wide mb-3 flex items-center gap-1.5">
            <CalendarDays size={13} />
            Потребность шаблона
          </h3>
          <div className="space-y-1 text-sm">
            {weekRanges.map((range, wi) => {
              const outside = outsideDaysPerWeek[wi];
              const weekBalance = supplyPerWeek[wi] - demandPerWeek[wi];
              return (
                <div key={wi} className="flex justify-between items-center">
                  <span className={`text-gray-600 ${outside === 7 ? 'text-gray-400' : ''}`}>
                    Нед {wi + 1} ({formatDate(range.start)}–{formatDate(range.end)})
                    {outside > 0 && outside < 7 && <span className="text-gray-400 text-xs ml-1">({outside}д вне)</span>}
                    {outside === 7 && <span className="text-gray-400 text-xs ml-1">(вне мес.)</span>}
                  </span>
                  <span className="flex items-center gap-2">
                    <span className="font-medium">{demandPerWeek[wi]}ч</span>
                    {weekBalance > 0 && <span className="text-xs text-emerald-600">+{weekBalance}</span>}
                    {weekBalance < 0 && <span className="text-xs text-red-600">{weekBalance}</span>}
                    {weekBalance === 0 && <span className="text-xs text-gray-400">=</span>}
                  </span>
                </div>
              );
            })}
            <div className="border-t border-gray-200 pt-1.5 flex justify-between font-semibold">
              <span className="text-gray-700">Итого</span>
              <span>{totalDemand}ч</span>
            </div>
          </div>
        </div>

        {/* ── Column 3: Balance ── */}
        <div>
          <h3 className="text-xs font-semibold text-gray-500 uppercase tracking-wide mb-3 flex items-center gap-1.5">
            {balance >= 0 ? <TrendingUp size={13} /> : <TrendingDown size={13} />}
            Баланс
          </h3>
          <div className="space-y-3">
            <div className={`p-3 rounded-lg ${
              balance >= 0 ? 'bg-emerald-50 border border-emerald-200' : 'bg-red-50 border border-red-200'
            }`}>
              <div className="flex justify-between text-sm">
                <span>Ресурс</span>
                <span className="font-medium">{totalSupply}ч</span>
              </div>
              <div className="flex justify-between text-sm">
                <span>Потребность</span>
                <span className="font-medium">{totalDemand}ч</span>
              </div>
              <div className={`border-t pt-1.5 mt-1.5 flex justify-between font-bold text-lg ${
                balance >= 0 ? 'border-emerald-300 text-emerald-700' : 'border-red-300 text-red-700'
              }`}>
                <span>{balance >= 0 ? 'Профицит' : 'Дефицит'}</span>
                <span className="flex items-center gap-1">
                  {balance >= 0 ? <TrendingUp size={16} /> : <TrendingDown size={16} />}
                  {balance >= 0 ? '+' : ''}{balance}ч
                </span>
              </div>
              {balance !== 0 && (
                <p className="text-xs mt-2 text-gray-500">
                  ≈ {Math.abs(Math.round(balance / 10))} смен ({Math.abs(balance)}ч ÷ 10ч)
                </p>
              )}
            </div>

            <div className="p-3 rounded-lg bg-gray-50 border border-gray-200">
              <h4 className="text-xs font-semibold text-gray-600 mb-1 flex items-center gap-1">
                <Minus size={12} />
                Месячный разброс
              </h4>
              <div className="text-sm text-gray-600 space-y-0.5">
                <div className="flex justify-between">
                  <span>Дней вне месяца</span>
                  <span className="font-medium">{totalOutsideDays}</span>
                </div>
                <div className="flex justify-between">
                  <span>Полных недель в месяце</span>
                  <span className="font-medium">{fullWeeksInMonth}</span>
                </div>
                <div className="flex justify-between">
                  <span>Целевые часы/мес (обычн.)</span>
                  <span className="font-medium">{normalMonthlyTarget}ч</span>
                </div>
                <div className="flex justify-between text-gray-500">
                  <span>Допустимый разброс</span>
                  <span className="font-medium">±10–20ч</span>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}

// Extract per-day shifts: for each day, get an array of 24h slices sorted by start hour
function buildDayShifts(week: SkeletonWeek) {
  const days: { cells: (string | null)[] }[][] = [];
  let maxRows = 0;

  for (let d = 0; d < DAYS_PER_WEEK; d++) {
    const offset = d * HOURS_PER_DAY;
    const dayShifts: { cells: (string | null)[]; startHour: number }[] = [];

    for (const row of week.rows) {
      const slice = row.cells.slice(offset, offset + HOURS_PER_DAY);
      const hasWork = slice.some(c => c !== null);
      if (!hasWork) continue;
      const startHour = slice.findIndex(c => c !== null);
      dayShifts.push({ cells: slice, startHour });
    }

    dayShifts.sort((a, b) => a.startHour - b.startHour);
    days.push(dayShifts);
    maxRows = Math.max(maxRows, dayShifts.length);
  }

  return { days, maxRows };
}

function WeekGrid({ week, weekRange, selectedMonth }: { week: SkeletonWeek; weekRange?: { start: Date; end: Date }; selectedMonth: number }) {
  const summary = useMemo(() => computeSummary(week), [week]);
  const { days, maxRows } = useMemo(() => buildDayShifts(week), [week]);

  // Daily totals: sum of all working cells per day
  const dailyTotals = useMemo(() => {
    return Array.from({ length: DAYS_PER_WEEK }, (_, d) => {
      const offset = d * HOURS_PER_DAY;
      let count = 0;
      for (let h = 0; h < HOURS_PER_DAY; h++) {
        count += summary.total[offset + h];
      }
      return count;
    });
  }, [summary]);

  return (
    <div className="border-t border-gray-200 overflow-auto max-h-[calc(100vh-300px)]">
      <table className="border-collapse select-none">
        <thead className="sticky top-0 z-20">
          {/* Day names row */}
          <tr className="bg-gray-50">
            <th className="sticky left-0 z-30 bg-gray-50 min-w-[100px] px-3 py-1 text-left text-xs font-semibold text-gray-500 border-b border-r border-gray-200">
              &nbsp;
            </th>
            {DAY_NAMES.map((day, di) => {
              let dateStr = '';
              if (weekRange) {
                const d = new Date(weekRange.start);
                d.setDate(d.getDate() + di);
                dateStr = `${String(d.getDate()).padStart(2, '0')}.${String(d.getMonth() + 1).padStart(2, '0')}.${d.getFullYear()}`;
              }
              const isOtherMonth = weekRange ? (() => { const d = new Date(weekRange.start); d.setDate(d.getDate() + di); return d.getMonth() !== selectedMonth; })() : false;
              return (
                <th
                  key={di}
                  colSpan={HOURS_PER_DAY}
                  className={`px-1 py-1 text-center text-xs font-semibold border-b border-gray-200 ${
                    isOtherMonth ? 'text-gray-300 bg-gray-100' : 'text-gray-500'
                  }`}
                >
                  {dailyTotals[di]} - {dateStr && `${dateStr} `}{day}
                </th>
              );
            })}
          </tr>
          {/* Hour numbers row */}
          <tr className="bg-gray-50">
            <th className="sticky left-0 z-30 bg-gray-50 min-w-[100px] px-3 py-1 border-b border-r border-gray-200"></th>
            {Array.from({ length: TOTAL_HOURS }, (_, h) => {
              const hour = h % HOURS_PER_DAY;
              const isDayBorder = hour === 0 && h > 0;
              return (
                <th
                  key={h}
                  className={`px-0 py-1 text-center text-[8px] font-normal border-b border-gray-200 w-[18px] min-w-[18px] ${
                    isDayBorder ? 'border-l-2 border-l-gray-300' : ''
                  } text-gray-400`}
                >
                  {hour}
                </th>
              );
            })}
          </tr>
        </thead>
        <tbody>
          {/* Summary rows */}
          <SummaryRow label="Всего" values={summary.total} colorClass="text-gray-700 bg-gray-100 font-semibold" dailyTotals={dailyTotals} />
          <SummaryRow label="Чат" values={summary.chat} colorClass="text-amber-700 bg-amber-50" />
          <SummaryRow label="Звонки" values={summary.calls} colorClass="text-emerald-700 bg-emerald-50" />
          <SummaryRow label="Серв/Унив" values={summary.service} colorClass="text-red-700 bg-red-50" />

          {/* Separator */}
          <tr>
            <td colSpan={TOTAL_HOURS + 1} className="h-1 bg-gray-300"></td>
          </tr>

          {/* Shift rows — per-day independent rendering */}
          {Array.from({ length: maxRows }, (_, ri) => (
            <tr key={ri} className={ri % 2 === 0 ? 'bg-white' : 'bg-gray-50/50'}>
              <td className={`sticky left-0 z-10 px-3 py-1 text-[11px] font-medium text-gray-500 border-r border-gray-200 whitespace-nowrap ${
                ri % 2 === 0 ? 'bg-white' : 'bg-gray-50'
              }`}>
                Сотрудник
              </td>
              {Array.from({ length: DAYS_PER_WEEK }, (_, d) => {
                const dayShift = days[d][ri]; // may be undefined if this day has fewer shifts
                return Array.from({ length: HOURS_PER_DAY }, (__, hour) => {
                  const globalH = d * HOURS_PER_DAY + hour;
                  const isDayBorder = hour === 0 && d > 0;
                  const sym = dayShift ? dayShift.cells[hour] : null;
                  return (
                    <td
                      key={globalH}
                      className={`p-0 ${isDayBorder ? 'border-l-2 border-l-gray-300' : ''}`}
                    >
                      <div
                        className={`w-[17px] h-[22px] border-r border-b border-gray-100 flex items-center justify-center text-[7px] font-bold text-white/80 ${cellColor(sym)}`}
                        title={`${DAY_NAMES[d]} ${hour}:00 — ${cellLabel(sym) || 'свободно'}`}
                      >
                        {sym || ''}
                      </div>
                    </td>
                  );
                });
              })}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function SummaryRow({ label, values, colorClass, dailyTotals }: { label: string; values: number[]; colorClass: string; dailyTotals?: number[] }) {
  const weekTotal = dailyTotals ? dailyTotals.reduce((a, b) => a + b, 0) : null;

  return (
    <tr className={colorClass}>
      <td className={`sticky left-0 z-10 px-3 py-0.5 text-[10px] font-medium border-r border-gray-200 whitespace-nowrap ${colorClass}`}>
        {label}{weekTotal !== null ? `: ${weekTotal}` : ''}
      </td>
      {Array.from({ length: TOTAL_HOURS }, (_, h) => {
        const val = values[h];
        const hour = h % HOURS_PER_DAY;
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
}
