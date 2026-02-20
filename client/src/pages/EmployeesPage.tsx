import { useEffect, useState } from 'react';
import { Plus, Pencil, Archive, RotateCcw, RefreshCw, X, Trash2 } from 'lucide-react';
import { employeesApi } from '../services/api';
import type { EmployeeListDto, CreateEmployeeRequest, UpdateEmployeeRequest } from '../types';

const ROLE_OPTIONS = ['Chat', 'Calls'] as const;
const BRIGADE_OPTIONS = [
  { key: 'MorningService', label: 'Morning Service', color: 'orange' },
  { key: 'MorningSub', label: 'Morning Sub', color: 'orange' },
  { key: 'Day', label: 'Day', color: 'sky' },
  { key: 'Evening', label: 'Evening', color: 'indigo' },
] as const;
const MORNING_BRIGADES = ['MorningService', 'MorningSub'];

const BRIGADE_BADGE: Record<string, string> = {
  MorningService: 'bg-orange-50 text-orange-700',
  MorningSub: 'bg-amber-50 text-amber-700',
  Day: 'bg-sky-50 text-sky-700',
  Evening: 'bg-indigo-50 text-indigo-700',
};
const BRIGADE_SHORT: Record<string, string> = {
  MorningService: 'Утр.серв.',
  MorningSub: 'Утр.подм.',
  Day: 'Дневная',
  Evening: 'Вечерняя',
};

type FormState = {
  firstName: string;
  lastName: string;
  allowedRoles: string[];
  brigades: string[];
  targetDaysPerWeek: number;
  maxConsecutiveDays: number;
  hasCustomShifts: boolean;
  isActive: boolean;
};

const emptyForm: FormState = { firstName: '', lastName: '', allowedRoles: [], brigades: [], targetDaysPerWeek: 4, maxConsecutiveDays: 4, hasCustomShifts: false, isActive: true };

export default function EmployeesPage() {
  const [employees, setEmployees] = useState<EmployeeListDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [showArchived, setShowArchived] = useState(false);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [form, setForm] = useState<FormState>({ ...emptyForm });
  const [error, setError] = useState<string | null>(null);
  const [syncMsg, setSyncMsg] = useState<string | null>(null);
  const [syncing, setSyncing] = useState(false);

  const load = async () => {
    setLoading(true);
    try {
      const data = await employeesApi.getAll(!showArchived);
      setEmployees(data);
    } catch { setError('Failed to load employees'); }
    setLoading(false);
  };

  useEffect(() => { load(); }, [showArchived]);

  const openCreate = () => {
    setEditingId(null);
    setForm({ ...emptyForm });
    setModalOpen(true);
  };

  const openEdit = (e: EmployeeListDto) => {
    setEditingId(e.id);
    setForm({ firstName: e.firstName, lastName: e.lastName, allowedRoles: [...e.allowedRoles], brigades: [...e.brigades], targetDaysPerWeek: e.targetDaysPerWeek, maxConsecutiveDays: e.maxConsecutiveDays, hasCustomShifts: e.hasCustomShifts, isActive: e.isActive });
    setModalOpen(true);
  };

  const toggleRole = (role: string) => {
    setForm(f => ({
      ...f,
      allowedRoles: f.allowedRoles.includes(role)
        ? f.allowedRoles.filter(r => r !== role)
        : [...f.allowedRoles, role],
    }));
  };

  const toggleBrigade = (brig: string) => {
    setForm(f => {
      if (f.brigades.includes(brig)) {
        return { ...f, brigades: f.brigades.filter(b => b !== brig) };
      }
      let next = [...f.brigades, brig];
      if (MORNING_BRIGADES.includes(brig)) {
        const other = brig === 'MorningService' ? 'MorningSub' : 'MorningService';
        next = next.filter(b => b !== other);
      }
      return { ...f, brigades: next };
    });
  };

  const handleSave = async () => {
    setError(null);
    try {
      if (editingId) {
        const data: UpdateEmployeeRequest = { ...form };
        await employeesApi.update(editingId, data);
      } else {
        const data: CreateEmployeeRequest = { firstName: form.firstName, lastName: form.lastName, allowedRoles: form.allowedRoles, brigades: form.brigades, targetDaysPerWeek: form.targetDaysPerWeek, maxConsecutiveDays: form.maxConsecutiveDays };
        await employeesApi.create(data);
      }
      setModalOpen(false);
      load();
    } catch { setError('Failed to save employee'); }
  };

  const handleArchive = async (id: number) => {
    if (!confirm('Archive this employee? They will be hidden from all tables.')) return;
    try { await employeesApi.archive(id); load(); } catch { setError('Failed to archive'); }
  };

  const handleRestore = async (id: number) => {
    try { await employeesApi.restore(id); load(); } catch { setError('Failed to restore'); }
  };

  const handleDelete = async (id: number) => {
    if (!confirm('Permanently delete this employee? This cannot be undone.')) return;
    try { await employeesApi.delete(id); load(); } catch { setError('Failed to delete'); }
  };

  const handleSync = async () => {
    setSyncing(true); setSyncMsg(null); setError(null);
    try {
      const res = await employeesApi.syncFromSheets();
      setSyncMsg(`Synced: ${res.created} new, ${res.alreadyExist} already exist${res.createdNames.length ? '. New: ' + res.createdNames.join(', ') : ''}`);
      load();
    } catch { setError('Failed to sync from Google Sheets'); }
    setSyncing(false);
  };

  const activeCount = employees.filter(e => e.isActive).length;
  const archivedCount = employees.filter(e => !e.isActive).length;

  return (
    <div className="p-8">
      <div className="flex items-center justify-between mb-6">
        <div>
          <h1 className="text-2xl font-bold text-gray-900">Employees</h1>
          <p className="text-sm text-gray-500 mt-1">
            {activeCount} active{archivedCount > 0 && showArchived ? `, ${archivedCount} archived` : ''}
          </p>
        </div>
        <div className="flex items-center gap-3">
          <label className="flex items-center gap-2 text-sm text-gray-600 cursor-pointer">
            <input type="checkbox" checked={showArchived} onChange={e => setShowArchived(e.target.checked)} className="rounded" />
            Show archived
          </label>
          <button onClick={handleSync} disabled={syncing} className="flex items-center gap-2 bg-gray-100 text-gray-700 px-3 py-2 rounded-lg hover:bg-gray-200 transition-colors text-sm font-medium disabled:opacity-50">
            <RefreshCw size={15} className={syncing ? 'animate-spin' : ''} /> Sync from Sheets
          </button>
          <button onClick={openCreate} className="flex items-center gap-2 bg-blue-600 text-white px-4 py-2 rounded-lg hover:bg-blue-700 transition-colors text-sm font-medium">
            <Plus size={16} /> Add Employee
          </button>
        </div>
      </div>

      {error && <div className="mb-4 p-3 bg-red-50 text-red-700 rounded-lg text-sm">{error}</div>}
      {syncMsg && <div className="mb-4 p-3 bg-green-50 text-green-700 rounded-lg text-sm">{syncMsg}</div>}

      {loading ? (
        <p className="text-gray-400">Loading...</p>
      ) : (
        <div className="bg-white rounded-xl shadow-sm border border-gray-200 overflow-hidden">
          <table className="w-full text-sm">
            <thead className="bg-gray-50 border-b border-gray-200">
              <tr>
                <th className="w-8 text-center px-2 py-3 font-medium text-gray-400">#</th>
                <th className="text-left px-4 py-3 font-medium text-gray-600">Name</th>
                <th className="text-left px-4 py-3 font-medium text-gray-600">Roles</th>
                <th className="text-left px-4 py-3 font-medium text-gray-600">Brigades</th>
                <th className="text-center px-4 py-3 font-medium text-gray-600">Days/Week</th>
                <th className="text-center px-4 py-3 font-medium text-gray-600">Max Consec.</th>
                <th className="text-center px-4 py-3 font-medium text-gray-600">Status</th>
                <th className="text-right px-4 py-3 font-medium text-gray-600">Actions</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-gray-100">
              {employees.map((emp, idx) => (
                <tr key={emp.id} className={`hover:bg-gray-50 transition-colors ${!emp.isActive ? 'opacity-50' : ''}`}>
                  <td className="text-center px-2 py-3 text-gray-400 text-xs">{idx + 1}</td>
                  <td className="px-4 py-3 font-medium text-gray-900">{emp.firstName} {emp.lastName}</td>
                  <td className="px-4 py-3">
                    {emp.allowedRoles.length > 0 ? (
                      <div className="flex flex-wrap gap-1">
                        {emp.allowedRoles.map(role => (
                          <span key={role} className="inline-block px-1.5 py-0.5 rounded text-[10px] font-medium bg-blue-50 text-blue-700">{role}</span>
                        ))}
                      </div>
                    ) : <span className="text-gray-400 text-xs">—</span>}
                  </td>
                  <td className="px-4 py-3">
                    {emp.brigades.length > 0 ? (
                      <div className="flex flex-wrap gap-1">
                        {emp.brigades.map(b => (
                          <span key={b} className={`inline-block px-1.5 py-0.5 rounded text-[10px] font-medium ${BRIGADE_BADGE[b] || 'bg-gray-50 text-gray-600'}`}>
                            {BRIGADE_SHORT[b] || b}
                          </span>
                        ))}
                      </div>
                    ) : <span className="text-gray-400 text-xs">—</span>}
                  </td>
                  <td className="px-4 py-3 text-center">{emp.targetDaysPerWeek}</td>
                  <td className="px-4 py-3 text-center">{emp.maxConsecutiveDays}</td>
                  <td className="px-4 py-3 text-center">
                    <span className={`inline-block px-2 py-0.5 rounded-full text-xs font-medium ${emp.isActive ? 'bg-green-100 text-green-700' : 'bg-gray-100 text-gray-500'}`}>
                      {emp.isActive ? 'Active' : 'Archived'}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-right whitespace-nowrap">
                    <button onClick={() => openEdit(emp)} className="p-1.5 text-gray-400 hover:text-blue-600 transition-colors" title="Edit"><Pencil size={15} /></button>
                    {emp.isActive ? (
                      <button onClick={() => handleArchive(emp.id)} className="p-1.5 text-gray-400 hover:text-amber-600 transition-colors" title="Archive"><Archive size={15} /></button>
                    ) : (
                      <>
                        <button onClick={() => handleRestore(emp.id)} className="p-1.5 text-gray-400 hover:text-green-600 transition-colors" title="Restore"><RotateCcw size={15} /></button>
                        <button onClick={() => handleDelete(emp.id)} className="p-1.5 text-gray-400 hover:text-red-600 transition-colors" title="Delete permanently"><Trash2 size={15} /></button>
                      </>
                    )}
                  </td>
                </tr>
              ))}
              {employees.length === 0 && (
                <tr><td colSpan={8} className="px-4 py-8 text-center text-gray-400">No employees found</td></tr>
              )}
            </tbody>
          </table>
        </div>
      )}

      {/* Modal */}
      {modalOpen && (
        <div className="fixed inset-0 bg-black/40 flex items-center justify-center z-50">
          <div className="bg-white rounded-xl shadow-xl w-full max-w-md p-6">
            <div className="flex items-center justify-between mb-4">
              <h2 className="text-lg font-semibold">{editingId ? 'Edit Employee' : 'New Employee'}</h2>
              <button onClick={() => setModalOpen(false)} className="text-gray-400 hover:text-gray-600"><X size={20} /></button>
            </div>
            <div className="space-y-3">
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">First Name *</label>
                  <input value={form.firstName} onChange={e => setForm(f => ({ ...f, firstName: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Last Name *</label>
                  <input value={form.lastName} onChange={e => setForm(f => ({ ...f, lastName: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
              </div>
              <div>
                <label className="block text-xs font-medium text-gray-600 mb-1">Allowed Roles</label>
                <div className="flex flex-wrap gap-2 mt-1">
                  {ROLE_OPTIONS.map(role => (
                    <button key={role} type="button" onClick={() => toggleRole(role)}
                      className={`px-3 py-1.5 rounded-lg text-xs font-medium border transition-colors ${
                        form.allowedRoles.includes(role) ? 'bg-blue-600 text-white border-blue-600' : 'bg-white text-gray-600 border-gray-300 hover:border-blue-400'
                      }`}>{role}</button>
                  ))}
                </div>
              </div>
              <div>
                <label className="block text-xs font-medium text-gray-600 mb-1">Brigades</label>
                <p className="text-[10px] text-gray-400 mb-1">Morning Service and Morning Sub are mutually exclusive</p>
                <div className="flex flex-wrap gap-2">
                  {BRIGADE_OPTIONS.map(({ key, label }) => (
                    <button key={key} type="button" onClick={() => toggleBrigade(key)}
                      className={`px-3 py-1.5 rounded-lg text-xs font-medium border transition-colors ${
                        form.brigades.includes(key) ? 'bg-blue-600 text-white border-blue-600' : 'bg-white text-gray-600 border-gray-300 hover:border-blue-400'
                      }`}>{label}</button>
                  ))}
                </div>
              </div>
              <div>
                <label className="flex items-center gap-2 cursor-pointer">
                  <input type="checkbox" checked={form.hasCustomShifts} onChange={e => setForm(f => ({ ...f, hasCustomShifts: e.target.checked }))} className="rounded" />
                  <span className="text-xs font-medium text-gray-600">Custom shifts (part-time — uses green cells from Wish Schedule)</span>
                </label>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Target Days/Week</label>
                  <input type="number" min={1} max={7} value={form.targetDaysPerWeek} onChange={e => setForm(f => ({ ...f, targetDaysPerWeek: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Max Consecutive Days</label>
                  <input type="number" min={1} max={7} value={form.maxConsecutiveDays} onChange={e => setForm(f => ({ ...f, maxConsecutiveDays: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
              </div>
            </div>
            <div className="flex justify-end gap-2 mt-6">
              <button onClick={() => setModalOpen(false)} className="px-4 py-2 text-sm text-gray-600 hover:text-gray-800">Cancel</button>
              <button onClick={handleSave} disabled={!form.firstName || !form.lastName} className="px-4 py-2 bg-blue-600 text-white text-sm rounded-lg hover:bg-blue-700 disabled:opacity-50 disabled:cursor-not-allowed">
                {editingId ? 'Save' : 'Create'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
