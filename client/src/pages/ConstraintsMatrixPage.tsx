import { useEffect, useState, useCallback } from 'react';
import { useParams, Link } from 'react-router-dom';
import { ArrowLeft, Loader2 } from 'lucide-react';
import { templatesApi, employeesApi, constraintsApi } from '../services/api';
import type { GoldenTemplateDetailDto, EmployeeListDto, EmployeeConstraintDto } from '../types';

type CellState = 'Required' | 'Blocked' | null;

export default function ConstraintsMatrixPage() {
  const { id } = useParams<{ id: string }>();
  const templateId = Number(id);

  const [template, setTemplate] = useState<GoldenTemplateDetailDto | null>(null);
  const [employees, setEmployees] = useState<EmployeeListDto[]>([]);
  const [constraints, setConstraints] = useState<EmployeeConstraintDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const [t, e, c] = await Promise.all([
        templatesApi.getById(templateId),
        employeesApi.getAll(true),
        constraintsApi.getByTemplate(templateId),
      ]);
      setTemplate(t);
      setEmployees(e);
      setConstraints(c);
    } catch {
      setError('Failed to load data');
    }
    setLoading(false);
  }, [templateId]);

  useEffect(() => { load(); }, [load]);

  // Build lookup map: "employeeId-dayOffset" → constraint
  const constraintMap = new Map<string, EmployeeConstraintDto>();
  constraints.forEach(c => constraintMap.set(`${c.employeeId}-${c.dayOffset}`, c));

  const getCellState = (empId: number, day: number): CellState => {
    const c = constraintMap.get(`${empId}-${day}`);
    return c ? (c.constraintType as CellState) : null;
  };

  const handleCellClick = async (empId: number, day: number) => {
    const key = `${empId}-${day}`;
    const existing = constraintMap.get(key);
    const currentState = existing ? (existing.constraintType as CellState) : null;

    setSaving(key);
    setError(null);

    try {
      if (currentState === null) {
        // Empty → Required (green)
        const created = await constraintsApi.create(templateId, {
          employeeId: empId,
          dayOffset: day,
          constraintType: 'Required',
        });
        setConstraints(prev => [...prev, created]);
      } else if (currentState === 'Required') {
        // Required → Blocked (red)
        const updated = await constraintsApi.update(templateId, existing!.id, {
          constraintType: 'Blocked',
        });
        setConstraints(prev => prev.map(c => c.id === existing!.id ? updated : c));
      } else {
        // Blocked → Empty (delete)
        await constraintsApi.delete(templateId, existing!.id);
        setConstraints(prev => prev.filter(c => c.id !== existing!.id));
      }
    } catch {
      setError('Failed to update constraint');
    }
    setSaving(null);
  };

  const totalDays = template ? template.weeksCount * 7 : 0;

  const dayLabel = (offset: number): string => {
    const dayNames = ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su'];
    return dayNames[offset % 7];
  };

  const weekLabel = (weekIdx: number): string => `W${weekIdx + 1}`;

  const cellColor = (state: CellState, isSaving: boolean): string => {
    if (isSaving) return 'bg-gray-200 animate-pulse';
    switch (state) {
      case 'Required': return 'bg-green-400 hover:bg-green-500 border-green-500';
      case 'Blocked': return 'bg-red-400 hover:bg-red-500 border-red-500';
      default: return 'bg-white hover:bg-gray-100 border-gray-200';
    }
  };

  const cellTitle = (state: CellState): string => {
    switch (state) {
      case 'Required': return 'Required (click → Blocked)';
      case 'Blocked': return 'Blocked (click → Clear)';
      default: return 'Empty (click → Required)';
    }
  };

  // Stats
  const requiredCount = constraints.filter(c => c.constraintType === 'Required').length;
  const blockedCount = constraints.filter(c => c.constraintType === 'Blocked').length;

  if (loading) return <div className="p-8 text-gray-400">Loading matrix...</div>;
  if (!template) return <div className="p-8 text-red-500">Template not found</div>;

  return (
    <div className="p-8">
      {/* Header */}
      <div className="flex items-center gap-3 mb-6">
        <Link to={`/templates/${templateId}`} className="p-2 text-gray-400 hover:text-gray-600 rounded-lg hover:bg-gray-100">
          <ArrowLeft size={20} />
        </Link>
        <div className="flex-1">
          <h1 className="text-2xl font-bold text-gray-900">Constraints Matrix</h1>
          <p className="text-sm text-gray-500">{template.name} · {template.startDate} — {template.endDate}</p>
        </div>
        {saving && <Loader2 size={18} className="animate-spin text-blue-500" />}
      </div>

      {error && <div className="mb-4 p-3 bg-red-50 text-red-700 rounded-lg text-sm">{error}</div>}

      {/* Legend + Stats */}
      <div className="flex items-center gap-6 mb-4">
        <div className="flex items-center gap-4 text-xs">
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-green-400 border border-green-500"></span>
            <span className="text-gray-600">Required</span>
          </div>
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-red-400 border border-red-500"></span>
            <span className="text-gray-600">Blocked</span>
          </div>
          <div className="flex items-center gap-1.5">
            <span className="w-4 h-4 rounded bg-white border border-gray-300"></span>
            <span className="text-gray-600">No constraint</span>
          </div>
        </div>
        <div className="text-xs text-gray-400">
          {requiredCount} required · {blockedCount} blocked · {employees.length} employees · {totalDays} days
        </div>
      </div>

      {/* Matrix */}
      <div className="bg-white rounded-xl shadow-sm border border-gray-200 overflow-auto max-h-[calc(100vh-240px)]">
        <table className="border-collapse">
          <thead className="sticky top-0 z-20">
            {/* Week row */}
            <tr className="bg-gray-50">
              <th className="sticky left-0 z-30 bg-gray-50 min-w-[160px] px-3 py-1 text-left text-xs font-semibold text-gray-500 border-b border-r border-gray-200">
                Employee
              </th>
              {Array.from({ length: template.weeksCount }, (_, w) => (
                <th
                  key={w}
                  colSpan={7}
                  className="px-1 py-1 text-center text-xs font-semibold text-gray-500 border-b border-gray-200"
                >
                  {weekLabel(w)}
                </th>
              ))}
            </tr>
            {/* Day row */}
            <tr className="bg-gray-50">
              <th className="sticky left-0 z-30 bg-gray-50 min-w-[160px] px-3 py-1 border-b border-r border-gray-200"></th>
              {Array.from({ length: totalDays }, (_, d) => {
                const isWeekend = d % 7 >= 5;
                const isWeekBorder = d % 7 === 0 && d > 0;
                return (
                  <th
                    key={d}
                    className={`px-0 py-1 text-center text-[10px] font-medium border-b border-gray-200 w-8 min-w-[32px] ${
                      isWeekend ? 'text-red-400' : 'text-gray-400'
                    } ${isWeekBorder ? 'border-l-2 border-l-gray-300' : ''}`}
                  >
                    {dayLabel(d)}
                  </th>
                );
              })}
            </tr>
          </thead>
          <tbody>
            {employees.map((emp, empIdx) => (
              <tr key={emp.id} className={empIdx % 2 === 0 ? 'bg-white' : 'bg-gray-50/50'}>
                <td className={`sticky left-0 z-10 px-3 py-1.5 text-xs font-medium text-gray-700 border-r border-gray-200 whitespace-nowrap ${
                  empIdx % 2 === 0 ? 'bg-white' : 'bg-gray-50'
                }`}>
                  {emp.lastName} {emp.firstName}
                </td>
                {Array.from({ length: totalDays }, (_, d) => {
                  const state = getCellState(emp.id, d);
                  const key = `${emp.id}-${d}`;
                  const isCellSaving = saving === key;
                  const isWeekBorder = d % 7 === 0 && d > 0;
                  return (
                    <td
                      key={d}
                      className={`p-0.5 ${isWeekBorder ? 'border-l-2 border-l-gray-300' : ''}`}
                    >
                      <button
                        onClick={() => handleCellClick(emp.id, d)}
                        disabled={isCellSaving}
                        title={cellTitle(state)}
                        className={`w-7 h-7 rounded border cursor-pointer transition-colors ${cellColor(state, isCellSaving)}`}
                      />
                    </td>
                  );
                })}
              </tr>
            ))}
            {employees.length === 0 && (
              <tr>
                <td colSpan={totalDays + 1} className="px-4 py-8 text-center text-gray-400 text-sm">
                  No active employees. Add employees first.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>

      {/* Hint */}
      <p className="mt-3 text-xs text-gray-400">
        Click cells to cycle: Empty → <span className="text-green-600 font-medium">Required</span> → <span className="text-red-600 font-medium">Blocked</span> → Empty. Changes are saved instantly.
      </p>
    </div>
  );
}
