import { useEffect, useState } from 'react';
import { Pencil, X } from 'lucide-react';
import { stationsApi } from '../services/api';
import type { StationListDto, UpdateStationRequest } from '../types';

const STATION_TYPES = ['Chat', 'Calls', 'Service'];
const START_TYPES = ['Floating', 'Fixed', 'Auto'];

export default function StationsPage() {
  const [stations, setStations] = useState<StationListDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [form, setForm] = useState({ name: '', stationType: 'Chat', startType: 'Floating', allowedStartHours: '', description: '' });
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      const data = await stationsApi.getAll();
      setStations(data);
    } catch { setError('Failed to load stations'); }
    setLoading(false);
  };

  useEffect(() => { load(); }, []);

  const openEdit = async (s: StationListDto) => {
    try {
      const detail = await stationsApi.getById(s.id);
      setEditingId(s.id);
      setForm({
        name: detail.name,
        stationType: detail.stationType,
        startType: detail.startType,
        allowedStartHours: detail.allowedStartHours?.join(', ') ?? '',
        description: detail.description ?? '',
      });
      setModalOpen(true);
    } catch { setError('Failed to load station details'); }
  };

  const parseHours = (str: string): number[] | undefined => {
    if (!str.trim()) return undefined;
    return str.split(',').map(s => parseInt(s.trim())).filter(n => !isNaN(n));
  };

  const handleSave = async () => {
    setError(null);
    if (!editingId) return;
    try {
      const hours = parseHours(form.allowedStartHours);
      const data: UpdateStationRequest = { name: form.name, stationType: form.stationType, startType: form.startType, allowedStartHours: hours, description: form.description || undefined };
      await stationsApi.update(editingId, data);
      setModalOpen(false);
      load();
    } catch { setError('Failed to save station'); }
  };

  const typeBadge = (type: string) => {
    const colors: Record<string, string> = {
      Chat: 'bg-blue-100 text-blue-700',
      Calls: 'bg-purple-100 text-purple-700',
      Service: 'bg-amber-100 text-amber-700',
    };
    return colors[type] ?? 'bg-gray-100 text-gray-700';
  };

  return (
    <div className="p-8">
      <div className="mb-6">
        <h1 className="text-2xl font-bold text-gray-900">Stations</h1>
        <p className="text-sm text-gray-500 mt-1">Fixed set of stations used in scheduling</p>
      </div>

      {error && <div className="mb-4 p-3 bg-red-50 text-red-700 rounded-lg text-sm">{error}</div>}

      {loading ? (
        <p className="text-gray-400">Loading...</p>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {stations.map(s => (
            <div key={s.id} className="bg-white rounded-xl shadow-sm border border-gray-200 p-5 hover:shadow-md transition-shadow">
              <div className="flex items-start justify-between mb-3">
                <h3 className="font-semibold text-gray-900">{s.name}</h3>
                <button onClick={() => openEdit(s)} className="p-1.5 text-gray-400 hover:text-blue-600" title="Edit"><Pencil size={14} /></button>
              </div>
              <div className="flex gap-2 mb-2">
                <span className={`px-2 py-0.5 rounded-full text-xs font-medium ${typeBadge(s.stationType)}`}>{s.stationType}</span>
                <span className="px-2 py-0.5 rounded-full text-xs font-medium bg-gray-100 text-gray-600">{s.startType}</span>
              </div>
              {s.description && <p className="text-xs text-gray-500 mt-2">{s.description}</p>}
            </div>
          ))}
          {stations.length === 0 && (
            <p className="text-gray-400 col-span-full text-center py-8">No stations configured. Seed them via the backend.</p>
          )}
        </div>
      )}

      {/* Edit Modal */}
      {modalOpen && (
        <div className="fixed inset-0 bg-black/40 flex items-center justify-center z-50">
          <div className="bg-white rounded-xl shadow-xl w-full max-w-md p-6">
            <div className="flex items-center justify-between mb-4">
              <h2 className="text-lg font-semibold">Edit Station</h2>
              <button onClick={() => setModalOpen(false)} className="text-gray-400 hover:text-gray-600"><X size={20} /></button>
            </div>
            <div className="space-y-3">
              <div>
                <label className="block text-xs font-medium text-gray-600 mb-1">Name</label>
                <input value={form.name} onChange={e => setForm(f => ({ ...f, name: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Type</label>
                  <select value={form.stationType} onChange={e => setForm(f => ({ ...f, stationType: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500">
                    {STATION_TYPES.map(t => <option key={t} value={t}>{t}</option>)}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Start Type</label>
                  <select value={form.startType} onChange={e => setForm(f => ({ ...f, startType: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500">
                    {START_TYPES.map(t => <option key={t} value={t}>{t}</option>)}
                  </select>
                </div>
              </div>
              <div>
                <label className="block text-xs font-medium text-gray-600 mb-1">Allowed Start Hours (comma-separated)</label>
                <input value={form.allowedStartHours} onChange={e => setForm(f => ({ ...f, allowedStartHours: e.target.value }))} placeholder="e.g. 7, 8, 9, 10" className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
              </div>
              <div>
                <label className="block text-xs font-medium text-gray-600 mb-1">Description</label>
                <textarea value={form.description} onChange={e => setForm(f => ({ ...f, description: e.target.value }))} rows={2} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
              </div>
            </div>
            <div className="flex justify-end gap-2 mt-6">
              <button onClick={() => setModalOpen(false)} className="px-4 py-2 text-sm text-gray-600 hover:text-gray-800">Cancel</button>
              <button onClick={handleSave} disabled={!form.name} className="px-4 py-2 bg-blue-600 text-white text-sm rounded-lg hover:bg-blue-700 disabled:opacity-50 disabled:cursor-not-allowed">
                Save
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
