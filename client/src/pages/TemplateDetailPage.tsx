import { useEffect, useState } from 'react';
import { useParams, Link } from 'react-router-dom';
import { ArrowLeft, Plus, Trash2, X, Grid3x3 } from 'lucide-react';
import { templatesApi, slotsApi, stationsApi } from '../services/api';
import type { GoldenTemplateDetailDto, TemplateSlotDto, StationListDto, CreateTemplateSlotRequest } from '../types';

export default function TemplateDetailPage() {
  const { id } = useParams<{ id: string }>();
  const templateId = Number(id);
  const [template, setTemplate] = useState<GoldenTemplateDetailDto | null>(null);
  const [stations, setStations] = useState<StationListDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [modalOpen, setModalOpen] = useState(false);
  const [form, setForm] = useState({ dayOffset: 0, stationId: 0, startHour: 7, shiftDurationHours: 10, lunchAtHour: 5, headcount: 1 });
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      const [t, s] = await Promise.all([templatesApi.getById(templateId), stationsApi.getAll()]);
      setTemplate(t);
      setStations(s);
    } catch { setError('Failed to load template'); }
    setLoading(false);
  };

  useEffect(() => { load(); }, [templateId]);

  const openCreate = () => {
    setForm({ dayOffset: 0, stationId: stations[0]?.id ?? 0, startHour: 7, shiftDurationHours: 10, lunchAtHour: 5, headcount: 1 });
    setModalOpen(true);
  };

  const handleSave = async () => {
    setError(null);
    try {
      const data: CreateTemplateSlotRequest = { ...form };
      await slotsApi.create(templateId, data);
      setModalOpen(false);
      load();
    } catch { setError('Failed to create slot'); }
  };

  const handleDeleteSlot = async (slotId: number) => {
    if (!confirm('Delete this slot?')) return;
    try {
      await slotsApi.delete(templateId, slotId);
      load();
    } catch { setError('Failed to delete slot'); }
  };

  // Group slots by dayOffset
  const slotsByDay = (template?.slots ?? []).reduce<Record<number, TemplateSlotDto[]>>((acc, slot) => {
    (acc[slot.dayOffset] ??= []).push(slot);
    return acc;
  }, {});

  const totalDays = template ? template.weeksCount * 7 : 0;
  const dayLabel = (offset: number) => {
    const weekNum = Math.floor(offset / 7) + 1;
    const dayNames = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];
    return `W${weekNum} ${dayNames[offset % 7]}`;
  };

  if (loading) return <div className="p-8 text-gray-400">Loading...</div>;
  if (!template) return <div className="p-8 text-red-500">Template not found</div>;

  return (
    <div className="p-8">
      <div className="flex items-center gap-3 mb-6">
        <Link to="/templates" className="p-2 text-gray-400 hover:text-gray-600 rounded-lg hover:bg-gray-100"><ArrowLeft size={20} /></Link>
        <div className="flex-1">
          <h1 className="text-2xl font-bold text-gray-900">{template.name}</h1>
          <p className="text-sm text-gray-500">{template.startDate} — {template.endDate} · {template.weeksCount} weeks · {template.slots.length} slots</p>
        </div>
        <Link to={`/templates/${templateId}/constraints`} className="flex items-center gap-2 bg-emerald-600 text-white px-4 py-2 rounded-lg hover:bg-emerald-700 transition-colors text-sm font-medium">
          <Grid3x3 size={16} /> Constraints Matrix
        </Link>
      </div>

      {error && <div className="mb-4 p-3 bg-red-50 text-red-700 rounded-lg text-sm">{error}</div>}

      <div className="flex items-center justify-between mb-4">
        <h2 className="text-lg font-semibold text-gray-800">Shift Slots</h2>
        <button onClick={openCreate} className="flex items-center gap-2 bg-blue-600 text-white px-3 py-1.5 rounded-lg hover:bg-blue-700 text-sm font-medium">
          <Plus size={14} /> Add Slot
        </button>
      </div>

      <div className="bg-white rounded-xl shadow-sm border border-gray-200 overflow-hidden">
        <table className="w-full text-sm">
          <thead className="bg-gray-50 border-b border-gray-200">
            <tr>
              <th className="text-left px-4 py-3 font-medium text-gray-600">Day</th>
              <th className="text-left px-4 py-3 font-medium text-gray-600">Station</th>
              <th className="text-center px-4 py-3 font-medium text-gray-600">Start</th>
              <th className="text-center px-4 py-3 font-medium text-gray-600">Duration</th>
              <th className="text-center px-4 py-3 font-medium text-gray-600">Lunch</th>
              <th className="text-center px-4 py-3 font-medium text-gray-600">Headcount</th>
              <th className="text-right px-4 py-3 font-medium text-gray-600">Actions</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-gray-100">
            {Array.from({ length: totalDays }, (_, d) => d).map(day => {
              const daySlots = slotsByDay[day];
              if (!daySlots) return null;
              return daySlots.map((slot, idx) => (
                <tr key={slot.id} className="hover:bg-gray-50">
                  {idx === 0 && (
                    <td className="px-4 py-2.5 font-medium text-gray-700" rowSpan={daySlots.length}>
                      {dayLabel(day)}
                    </td>
                  )}
                  <td className="px-4 py-2.5">{slot.stationName}</td>
                  <td className="px-4 py-2.5 text-center">{String(slot.startHour).padStart(2, '0')}:00</td>
                  <td className="px-4 py-2.5 text-center">{slot.shiftDurationHours}h</td>
                  <td className="px-4 py-2.5 text-center">+{slot.lunchAtHour}h</td>
                  <td className="px-4 py-2.5 text-center">{slot.headcount}</td>
                  <td className="px-4 py-2.5 text-right">
                    <button onClick={() => handleDeleteSlot(slot.id)} className="p-1 text-gray-400 hover:text-red-600"><Trash2 size={14} /></button>
                  </td>
                </tr>
              ));
            })}
            {template.slots.length === 0 && (
              <tr><td colSpan={7} className="px-4 py-8 text-center text-gray-400">No slots yet. Add the first shift slot.</td></tr>
            )}
          </tbody>
        </table>
      </div>

      {/* Modal */}
      {modalOpen && (
        <div className="fixed inset-0 bg-black/40 flex items-center justify-center z-50">
          <div className="bg-white rounded-xl shadow-xl w-full max-w-md p-6">
            <div className="flex items-center justify-between mb-4">
              <h2 className="text-lg font-semibold">Add Slot</h2>
              <button onClick={() => setModalOpen(false)} className="text-gray-400 hover:text-gray-600"><X size={20} /></button>
            </div>
            <div className="space-y-3">
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Day Offset (0-{totalDays - 1})</label>
                  <input type="number" min={0} max={totalDays - 1} value={form.dayOffset} onChange={e => setForm(f => ({ ...f, dayOffset: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Station *</label>
                  <select value={form.stationId} onChange={e => setForm(f => ({ ...f, stationId: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500">
                    {stations.map(s => <option key={s.id} value={s.id}>{s.name}</option>)}
                  </select>
                </div>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Start Hour (0-23)</label>
                  <input type="number" min={0} max={23} value={form.startHour} onChange={e => setForm(f => ({ ...f, startHour: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Shift Duration (h)</label>
                  <input type="number" min={1} max={12} value={form.shiftDurationHours} onChange={e => setForm(f => ({ ...f, shiftDurationHours: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Lunch at Hour</label>
                  <input type="number" min={1} max={10} value={form.lunchAtHour} onChange={e => setForm(f => ({ ...f, lunchAtHour: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Headcount</label>
                  <input type="number" min={1} max={10} value={form.headcount} onChange={e => setForm(f => ({ ...f, headcount: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
              </div>
            </div>
            <div className="flex justify-end gap-2 mt-6">
              <button onClick={() => setModalOpen(false)} className="px-4 py-2 text-sm text-gray-600 hover:text-gray-800">Cancel</button>
              <button onClick={handleSave} className="px-4 py-2 bg-blue-600 text-white text-sm rounded-lg hover:bg-blue-700">Create</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
