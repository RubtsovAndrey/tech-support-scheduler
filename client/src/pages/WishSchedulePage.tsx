import { useEffect, useState, useCallback, useRef } from 'react';
import { sheetsApi, weeklyConstraintsApi, employeesApi } from '../services/api';
import type { WishScheduleDto, EmployeeListDto } from '../types';

type ConstraintMap = Record<string, 'Required' | 'Blocked'>;
// key now includes weekIndex
const cKey = (empId: number, week: number, day: number, hour: number) => `${empId}:${week}:${day}:${hour}`;

type PaintMode = 'Required' | 'Blocked' | null;

const WEEK_COUNT = 6;
const WEEK_LABELS = ['Неделя 1', 'Неделя 2', 'Неделя 3', 'Неделя 4', 'Неделя 5', 'Неделя 6'];

export default function WishSchedulePage() {
  const [data, setData] = useState<WishScheduleDto | null>(null);
  const [employees, setEmployees] = useState<EmployeeListDto[]>([]);
  const [constraints, setConstraints] = useState<ConstraintMap>({});
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [paintMode, setPaintMode] = useState<PaintMode>(null);
  const [expandedWeeks, setExpandedWeeks] = useState<Set<number>>(new Set([0]));
  const [copying, setCopying] = useState(false);
  const isPainting = useRef(false);
  const paintType = useRef<'Required' | 'Blocked'>('Required');
  const paintAction = useRef<'add' | 'remove'>('add');

  useEffect(() => {
    Promise.all([
      sheetsApi.getWishSchedule(),
      weeklyConstraintsApi.getAll(),
      employeesApi.getAll(true),
    ])
      .then(([wishData, constraintData, empData]) => {
        setData(wishData);
        setEmployees(empData);
        const map: ConstraintMap = {};
        constraintData.forEach(c => {
          map[cKey(c.employeeId, c.weekIndex, c.dayOfWeek, c.hour)] = c.constraintType;
        });
        setConstraints(map);
      })
      .catch(err => setError(err?.response?.data?.detail ?? 'Failed to load data'))
      .finally(() => setLoading(false));
  }, []);

  const findEmployeeId = useCallback((name: string): number | null => {
    const emp = employees.find(e => `${e.firstName} ${e.lastName}` === name);
    return emp?.id ?? null;
  }, [employees]);

  const toggleCell = useCallback(async (empId: number, weekIndex: number, dayOfWeek: number, hour: number, type: 'Required' | 'Blocked') => {
    const key = cKey(empId, weekIndex, dayOfWeek, hour);
    const current = constraints[key];

    if (current === type) {
      setConstraints(prev => { const next = { ...prev }; delete next[key]; return next; });
    } else {
      setConstraints(prev => ({ ...prev, [key]: type }));
    }

    try {
      await weeklyConstraintsApi.toggle({ employeeId: empId, weekIndex, dayOfWeek, hour, constraintType: type });
    } catch {
      if (current) {
        setConstraints(prev => ({ ...prev, [key]: current }));
      } else {
        setConstraints(prev => { const next = { ...prev }; delete next[key]; return next; });
      }
    }
  }, [constraints]);

  const handleMouseDown = useCallback((empId: number, weekIndex: number, dayOfWeek: number, hour: number, e: React.MouseEvent) => {
    e.preventDefault();
    const type: 'Required' | 'Blocked' = e.button === 2 ? 'Blocked' : (paintMode ?? 'Required');
    const key = cKey(empId, weekIndex, dayOfWeek, hour);
    const current = constraints[key];
    isPainting.current = true;
    paintType.current = type;
    paintAction.current = current === type ? 'remove' : 'add';
    toggleCell(empId, weekIndex, dayOfWeek, hour, type);
  }, [constraints, paintMode, toggleCell]);

  const handleMouseEnter = useCallback((empId: number, weekIndex: number, dayOfWeek: number, hour: number) => {
    if (!isPainting.current) return;
    const key = cKey(empId, weekIndex, dayOfWeek, hour);
    const current = constraints[key];
    if (paintAction.current === 'add' && current !== paintType.current) {
      toggleCell(empId, weekIndex, dayOfWeek, hour, paintType.current);
    } else if (paintAction.current === 'remove' && current === paintType.current) {
      toggleCell(empId, weekIndex, dayOfWeek, hour, paintType.current);
    }
  }, [constraints, toggleCell]);

  useEffect(() => {
    const up = () => { isPainting.current = false; };
    window.addEventListener('mouseup', up);
    return () => window.removeEventListener('mouseup', up);
  }, []);

  // Copy week 1 to all others
  const copyWeek1ToAll = useCallback(async () => {
    setCopying(true);
    try {
      await weeklyConstraintsApi.copyWeek({ sourceWeek: 0, targetWeeks: [1, 2, 3, 4, 5] });
      // Reload constraints
      const constraintData = await weeklyConstraintsApi.getAll();
      const map: ConstraintMap = {};
      constraintData.forEach(c => {
        map[cKey(c.employeeId, c.weekIndex, c.dayOfWeek, c.hour)] = c.constraintType;
      });
      setConstraints(map);
    } catch (err) {
      console.error('Failed to copy week', err);
    } finally {
      setCopying(false);
    }
  }, []);

  // Copy week 1 to odd (0,2,4), week 2 to even (1,3,5)
  const copyOddEven = useCallback(async () => {
    setCopying(true);
    try {
      await weeklyConstraintsApi.copyWeek({ sourceWeek: 0, targetWeeks: [2, 4] });
      await weeklyConstraintsApi.copyWeek({ sourceWeek: 1, targetWeeks: [3, 5] });
      const constraintData = await weeklyConstraintsApi.getAll();
      const map: ConstraintMap = {};
      constraintData.forEach(c => {
        map[cKey(c.employeeId, c.weekIndex, c.dayOfWeek, c.hour)] = c.constraintType;
      });
      setConstraints(map);
    } catch (err) {
      console.error('Failed to copy weeks', err);
    } finally {
      setCopying(false);
    }
  }, []);

  const toggleWeekExpanded = useCallback((wi: number) => {
    setExpandedWeeks(prev => {
      const next = new Set(prev);
      if (next.has(wi)) next.delete(wi);
      else next.add(wi);
      return next;
    });
  }, []);

  if (loading) return <div className="p-8 text-gray-400">Loading wish schedule...</div>;
  if (error) return <div className="p-8"><div className="p-4 bg-red-50 text-red-700 rounded-lg">{error}</div></div>;
  if (!data || data.employees.length === 0) return <div className="p-8 text-gray-400">No data found</div>;

  const { dayNames, hoursPerDay } = data;
  const totalHours = hoursPerDay * dayNames.length;

  // Filter wish schedule to only active employees, sorted by SortOrder
  const activeNames = new Set(employees.map(e => `${e.firstName} ${e.lastName}`));
  const sortMap = new Map(employees.map(e => [`${e.firstName} ${e.lastName}`, e.sortOrder]));
  const wishEmps = data.employees
    .filter(e => activeNames.has(e.name))
    .sort((a, b) => (sortMap.get(a.name) ?? 999) - (sortMap.get(b.name) ?? 999));

  const cellBg = (canWork: boolean, wantsToWork: boolean, constraint?: 'Required' | 'Blocked'): string => {
    if (constraint === 'Required') return 'bg-emerald-400';
    if (constraint === 'Blocked') return 'bg-red-400';
    if (canWork && wantsToWork) return 'bg-gradient-to-br from-blue-400 to-violet-500';
    if (canWork) return 'bg-blue-400';
    if (wantsToWork) return 'bg-violet-500';
    return 'bg-white';
  };

  const cellTitle = (name: string, day: string, hour: number, canWork: boolean, wantsToWork: boolean, constraint?: string): string => {
    const parts: string[] = [];
    if (constraint) parts.push(constraint === 'Required' ? 'REQUIRED' : 'BLOCKED');
    if (canWork) parts.push('Can work');
    if (wantsToWork) parts.push('Wants to work');
    return `${name} — ${day} ${hour}:00${parts.length ? ' — ' + parts.join(' · ') : ''}`;
  };

  // Compute per-employee stats for a given week
  const getEmpStats = (empName: string, weekIndex: number) => {
    const empId = findEmployeeId(empName);
    const emp = wishEmps.find(e => e.name === empName);
    let blue = 0, red = 0, green = 0;
    if (!emp || !empId) return { blue, red, green };
    for (let h = 0; h < totalHours; h++) {
      const hour = h % hoursPerDay;
      const dayIdx = Math.floor(h / hoursPerDay);
      const constraint = constraints[cKey(empId, weekIndex, dayIdx, hour)];
      if (constraint === 'Required') green++;
      else if (constraint === 'Blocked') red++;
      else if (emp.canWork[h]) blue++;
    }
    return { blue, red, green };
  };

  const renderWeekTable = (wi: number) => (
    <div
      className="bg-white rounded-xl shadow-sm border border-gray-200 overflow-auto max-h-[calc(100vh-360px)]"
      onContextMenu={e => e.preventDefault()}
    >
      <table className="border-collapse select-none">
        <thead className="sticky top-0 z-20">
          <tr className="bg-gray-50">
            <th className="sticky left-0 z-30 bg-gray-50 min-w-[140px] px-3 py-1 text-left text-xs font-semibold text-gray-500 border-b border-r border-gray-200">
              Employee
            </th>
            <th className="sticky z-30 bg-gray-50 min-w-[90px] px-1 py-1 text-center text-[9px] font-semibold text-gray-400 border-b border-r border-gray-200"
              style={{ left: '140px' }}>
              Stats
            </th>
            {dayNames.map((day, di) => (
              <th key={di} colSpan={hoursPerDay}
                className="px-1 py-1 text-center text-xs font-semibold text-gray-500 border-b border-gray-200">
                {day}
              </th>
            ))}
          </tr>
          <tr className="bg-gray-50">
            <th className="sticky left-0 z-30 bg-gray-50 min-w-[140px] px-3 py-1 border-b border-r border-gray-200"></th>
            <th className="sticky z-30 bg-gray-50 min-w-[90px] px-1 py-1 border-b border-r border-gray-200"
              style={{ left: '140px' }}></th>
            {Array.from({ length: totalHours }, (_, h) => {
              const hour = h % hoursPerDay;
              const isDayBorder = hour === 0 && h > 0;
              return (
                <th key={h}
                  className={`px-0 py-1 text-center text-[8px] font-normal border-b border-gray-200 w-[18px] min-w-[18px] ${
                    isDayBorder ? 'border-l-2 border-l-gray-300' : ''
                  } text-gray-400`}>
                  {hour}
                </th>
              );
            })}
          </tr>
        </thead>
        <tbody>
          {wishEmps.map((emp, empIdx) => {
            const empId = findEmployeeId(emp.name);
            const stats = getEmpStats(emp.name, wi);
            return (
              <tr key={empIdx} className={empIdx % 2 === 0 ? 'bg-white' : 'bg-gray-50/50'}>
                <td className={`sticky left-0 z-10 px-3 py-1 text-[11px] font-medium text-gray-700 border-r border-gray-200 whitespace-nowrap ${
                  empIdx % 2 === 0 ? 'bg-white' : 'bg-gray-50'
                }`}>
                  {emp.name}
                </td>
                <td className={`sticky z-10 px-1 py-1 text-[9px] font-mono border-r border-gray-200 whitespace-nowrap ${
                  empIdx % 2 === 0 ? 'bg-white' : 'bg-gray-50'
                }`} style={{ left: '140px' }}>
                  <span className="inline-flex items-center gap-0.5">
                    <span className="w-2 h-2 rounded-sm bg-blue-400 inline-block"></span>
                    <span className="text-blue-600">{stats.blue}</span>
                  </span>
                  {' '}
                  <span className="inline-flex items-center gap-0.5">
                    <span className="w-2 h-2 rounded-sm bg-red-400 inline-block"></span>
                    <span className="text-red-600">{stats.red}</span>
                  </span>
                  {' '}
                  <span className="inline-flex items-center gap-0.5">
                    <span className="w-2 h-2 rounded-sm bg-emerald-400 inline-block"></span>
                    <span className="text-emerald-600">{stats.green}</span>
                  </span>
                </td>
                {Array.from({ length: totalHours }, (_, h) => {
                  const canWork = emp.canWork[h] ?? false;
                  const wantsToWork = emp.wantsToWork[h] ?? false;
                  const hour = h % hoursPerDay;
                  const dayIdx = Math.floor(h / hoursPerDay);
                  const isDayBorder = hour === 0 && h > 0;
                  const constraint = empId ? constraints[cKey(empId, wi, dayIdx, hour)] : undefined;
                  return (
                    <td key={h}
                      className={`p-0 ${isDayBorder ? 'border-l-2 border-l-gray-300' : ''}`}
                      onMouseDown={empId ? (e) => handleMouseDown(empId, wi, dayIdx, hour, e) : undefined}
                      onMouseEnter={empId ? () => handleMouseEnter(empId, wi, dayIdx, hour) : undefined}
                    >
                      <div
                        className={`w-[17px] h-[22px] border-r border-b border-gray-100 ${cellBg(canWork, wantsToWork, constraint)} ${empId && paintMode ? 'cursor-crosshair' : ''}`}
                        title={cellTitle(emp.name, dayNames[dayIdx], hour, canWork, wantsToWork, constraint)}
                      />
                    </td>
                  );
                })}
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );

  return (
    <div className="p-8">
      <div className="flex items-center justify-between mb-6">
        <div>
          <h1 className="text-2xl font-bold text-gray-900">Wish Schedule</h1>
          <p className="text-sm text-gray-500 mt-1">Employee availability &amp; constraints · {WEEK_COUNT} weeks</p>
        </div>
        <div className="flex items-center gap-2">
          <span className="text-xs text-gray-500 mr-2">Paint mode:</span>
          {(['Required', 'Blocked'] as const).map(mode => (
            <button
              key={mode}
              onClick={() => setPaintMode(prev => prev === mode ? null : mode)}
              className={`px-3 py-1.5 rounded-lg text-xs font-medium border transition-colors ${
                paintMode === mode
                  ? mode === 'Required' ? 'bg-emerald-600 text-white border-emerald-600' : 'bg-red-600 text-white border-red-600'
                  : 'bg-white text-gray-600 border-gray-300 hover:border-gray-400'
              }`}
            >
              {mode === 'Required' ? 'Required (green)' : 'Blocked (red)'}
            </button>
          ))}
          {paintMode && (
            <button onClick={() => setPaintMode(null)} className="px-2 py-1.5 text-xs text-gray-400 hover:text-gray-600">Clear mode</button>
          )}
        </div>
      </div>

      {/* Legend + Copy Buttons */}
      <div className="flex items-center justify-between mb-4">
        <div className="flex items-center gap-4 text-xs">
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-blue-400"></span>
            <span className="text-gray-600">Can work</span>
          </div>
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-violet-500"></span>
            <span className="text-gray-600">Wants to work</span>
          </div>
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-gradient-to-br from-blue-400 to-violet-500"></span>
            <span className="text-gray-600">Both</span>
          </div>
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-emerald-400"></span>
            <span className="text-gray-600">Required</span>
          </div>
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-red-400"></span>
            <span className="text-gray-600">Blocked</span>
          </div>
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-white border border-gray-300"></span>
            <span className="text-gray-600">Unavailable</span>
          </div>
        </div>
        <div className="flex items-center gap-2">
          <button
            onClick={copyWeek1ToAll}
            disabled={copying}
            className="px-3 py-1.5 rounded-lg text-xs font-medium border border-indigo-300 bg-indigo-50 text-indigo-700 hover:bg-indigo-100 disabled:opacity-50 transition-colors"
          >
            {copying ? '...' : 'Нед.1 → все'}
          </button>
          <button
            onClick={copyOddEven}
            disabled={copying}
            className="px-3 py-1.5 rounded-lg text-xs font-medium border border-purple-300 bg-purple-50 text-purple-700 hover:bg-purple-100 disabled:opacity-50 transition-colors"
          >
            {copying ? '...' : 'Нед.1→нечёт, Нед.2→чёт'}
          </button>
        </div>
      </div>

      {paintMode && (
        <div className={`mb-3 px-3 py-2 rounded-lg text-xs font-medium ${paintMode === 'Required' ? 'bg-emerald-50 text-emerald-700' : 'bg-red-50 text-red-700'}`}>
          Click and drag to paint <strong>{paintMode}</strong> cells. Click again to remove. Right-click always paints Blocked.
        </div>
      )}

      {/* Week tabs */}
      <div className="flex gap-1 mb-3">
        {Array.from({ length: WEEK_COUNT }, (_, wi) => (
          <button
            key={wi}
            onClick={() => toggleWeekExpanded(wi)}
            className={`px-3 py-1.5 rounded-t-lg text-xs font-medium border transition-colors ${
              expandedWeeks.has(wi)
                ? 'bg-white text-gray-900 border-gray-200 border-b-white shadow-sm'
                : 'bg-gray-100 text-gray-500 border-transparent hover:bg-gray-200'
            }`}
          >
            {WEEK_LABELS[wi]}
          </button>
        ))}
      </div>

      {/* Week tables */}
      {Array.from({ length: WEEK_COUNT }, (_, wi) => (
        expandedWeeks.has(wi) && (
          <div key={wi} className="mb-4">
            <div className="text-xs font-semibold text-gray-500 mb-1">{WEEK_LABELS[wi]}</div>
            {renderWeekTable(wi)}
          </div>
        )
      ))}
    </div>
  );
}
