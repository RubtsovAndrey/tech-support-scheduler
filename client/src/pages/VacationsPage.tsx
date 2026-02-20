import { useEffect, useState, useMemo } from 'react';
import { sheetsApi, employeesApi } from '../services/api';
import type { VacationScheduleDto, EmployeeListDto } from '../types';

const MONTHS_RU = [
  'Январь', 'Февраль', 'Март', 'Апрель', 'Май', 'Июнь',
  'Июль', 'Август', 'Сентябрь', 'Октябрь', 'Ноябрь', 'Декабрь',
];

interface VacationByMonth {
  month: number; // 1-12
  label: string;
  employees: { name: string; days: number[] }[];
}

export default function VacationsPage() {
  const [vacData, setVacData] = useState<VacationScheduleDto | null>(null);
  const [employees, setEmployees] = useState<EmployeeListDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([
      sheetsApi.getVacations(),
      employeesApi.getAll(true),
    ])
      .then(([vac, emps]) => {
        setVacData(vac);
        setEmployees(emps);
      })
      .catch(err => setError(err?.response?.data?.detail ?? 'Failed to load vacations'))
      .finally(() => setLoading(false));
  }, []);

  // Build sorted, filtered vacation data grouped by month
  const monthlyData = useMemo((): VacationByMonth[] => {
    if (!vacData) return [];

    // Build employee sort order map and active name set from DB employees
    const sortMap = new Map<string, number>();
    const activeNames = new Set<string>();
    employees.forEach(e => {
      const fullName = `${e.firstName} ${e.lastName}`;
      sortMap.set(fullName, e.sortOrder);
      activeNames.add(fullName);
    });

    // Filter vacation employees: only active ones with vacation days
    const filtered = vacData.employees
      .filter(ve => activeNames.has(ve.name) && ve.vacationDates.length > 0);

    // Group dates by month per employee
    const months: VacationByMonth[] = [];

    for (let m = 1; m <= 12; m++) {
      const monthStr = String(m).padStart(2, '0');
      const prefix = `${vacData.year}-${monthStr}-`;

      const empsInMonth: { name: string; days: number[]; sortOrder: number }[] = [];

      for (const ve of filtered) {
        const days = ve.vacationDates
          .filter(d => d.startsWith(prefix))
          .map(d => parseInt(d.substring(8)))
          .sort((a, b) => a - b);

        if (days.length > 0) {
          empsInMonth.push({
            name: ve.name,
            days,
            sortOrder: sortMap.get(ve.name) ?? 999,
          });
        }
      }

      // Sort by SortOrder from wish schedule
      empsInMonth.sort((a, b) => a.sortOrder - b.sortOrder);

      months.push({
        month: m,
        label: MONTHS_RU[m - 1],
        employees: empsInMonth.map(({ name, days }) => ({ name, days })),
      });
    }

    return months;
  }, [vacData, employees]);

  // Format days as ranges: [1,2,3,5,6,10] → "1–3, 5–6, 10"
  const formatDays = (days: number[]): string => {
    if (days.length === 0) return '';
    const ranges: string[] = [];
    let start = days[0], end = days[0];
    for (let i = 1; i < days.length; i++) {
      if (days[i] === end + 1) {
        end = days[i];
      } else {
        ranges.push(start === end ? `${start}` : `${start}–${end}`);
        start = end = days[i];
      }
    }
    ranges.push(start === end ? `${start}` : `${start}–${end}`);
    return ranges.join(', ');
  };

  // Total vacation days per active employee
  const totalsByEmployee = useMemo(() => {
    if (!vacData) return new Map<string, number>();
    const activeNames = new Set(employees.map(e => `${e.firstName} ${e.lastName}`));
    const map = new Map<string, number>();
    vacData.employees
      .filter(ve => activeNames.has(ve.name))
      .forEach(ve => map.set(ve.name, ve.vacationDates.length));
    return map;
  }, [vacData, employees]);

  if (loading) return <div className="p-8 text-gray-400">Loading vacations...</div>;
  if (error) return <div className="p-8"><div className="p-4 bg-red-50 text-red-700 rounded-lg">{error}</div></div>;
  if (!vacData) return <div className="p-8 text-gray-400">No data found</div>;

  const hasAnyVacations = monthlyData.some(m => m.employees.length > 0);

  return (
    <div className="p-8">
      <div className="mb-6">
        <h1 className="text-2xl font-bold text-gray-900">Vacations {vacData.year}</h1>
        <p className="text-sm text-gray-500 mt-1">Employee vacation days from Google Sheets</p>
      </div>

      {/* Summary */}
      <div className="bg-white rounded-xl shadow-sm border border-gray-200 p-5 mb-6">
        <h2 className="text-sm font-semibold text-gray-700 mb-3">Summary</h2>
        <div className="flex flex-wrap gap-3">
          {employees
            .sort((a, b) => a.sortOrder - b.sortOrder)
            .map(e => {
              const name = `${e.firstName} ${e.lastName}`;
              const total = totalsByEmployee.get(name) ?? 0;
              return (
                <div key={e.id} className={`px-3 py-1.5 rounded-lg text-xs border ${total > 0 ? 'bg-amber-50 border-amber-200 text-amber-800' : 'bg-gray-50 border-gray-200 text-gray-500'}`}>
                  <span className="font-medium">{e.lastName}</span> <span className="text-gray-400">·</span> {total} д.
                </div>
              );
            })}
        </div>
      </div>

      {!hasAnyVacations ? (
        <p className="text-gray-400 text-center py-8">No vacation days set for {vacData.year}</p>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {monthlyData.map(m => (
            <div key={m.month} className="bg-white rounded-xl shadow-sm border border-gray-200 p-5">
              <h3 className="font-semibold text-gray-900 mb-3">{m.label}</h3>
              {m.employees.length === 0 ? (
                <p className="text-xs text-gray-400">Нет отпусков</p>
              ) : (
                <div className="space-y-1.5">
                  {m.employees.map(emp => (
                    <div key={emp.name} className="flex items-baseline justify-between gap-2">
                      <span className="text-xs font-medium text-gray-700 truncate">{emp.name}</span>
                      <span className="text-xs text-amber-600 whitespace-nowrap font-mono">
                        {formatDays(emp.days)}
                      </span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
