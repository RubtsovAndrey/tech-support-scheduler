import { useEffect, useState } from 'react';
import { Plus, Pencil, Trash2, X, ChevronRight, Calendar } from 'lucide-react';
import { templatesApi } from '../services/api';
import { Link } from 'react-router-dom';
import type { GoldenTemplateListDto, CreateGoldenTemplateRequest, UpdateGoldenTemplateRequest } from '../types';

export default function TemplatesPage() {
  const [templates, setTemplates] = useState<GoldenTemplateListDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [showAll, setShowAll] = useState(false);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [form, setForm] = useState({ name: '', startDate: '', endDate: '', weeksCount: 6, isActive: true, googleSheetId: '' });
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      const data = await templatesApi.getAll(!showAll);
      setTemplates(data);
    } catch { setError('Failed to load templates'); }
    setLoading(false);
  };

  useEffect(() => { load(); }, [showAll]);

  const openCreate = () => {
    setEditingId(null);
    setForm({ name: '', startDate: '', endDate: '', weeksCount: 6, isActive: true, googleSheetId: '' });
    setModalOpen(true);
  };

  const openEdit = (t: GoldenTemplateListDto) => {
    setEditingId(t.id);
    setForm({ name: t.name, startDate: t.startDate, endDate: t.endDate, weeksCount: t.weeksCount, isActive: t.isActive, googleSheetId: t.googleSheetId ?? '' });
    setModalOpen(true);
  };

  const handleSave = async () => {
    setError(null);
    try {
      if (editingId) {
        const data: UpdateGoldenTemplateRequest = { ...form, googleSheetId: form.googleSheetId || undefined };
        await templatesApi.update(editingId, data);
      } else {
        const data: CreateGoldenTemplateRequest = { name: form.name, startDate: form.startDate, endDate: form.endDate, weeksCount: form.weeksCount, googleSheetId: form.googleSheetId || undefined };
        await templatesApi.create(data);
      }
      setModalOpen(false);
      load();
    } catch { setError('Failed to save template'); }
  };

  const handleDelete = async (id: number) => {
    if (!confirm('Delete this template?')) return;
    try {
      await templatesApi.delete(id);
      load();
    } catch { setError('Failed to delete. Template may have associated schedules.'); }
  };

  return (
    <div className="p-8">
      <div className="flex items-center justify-between mb-6">
        <div>
          <h1 className="text-2xl font-bold text-gray-900">Golden Templates</h1>
          <p className="text-sm text-gray-500 mt-1">{templates.length} template{templates.length !== 1 ? 's' : ''}</p>
        </div>
        <div className="flex items-center gap-3">
          <label className="flex items-center gap-2 text-sm text-gray-600">
            <input type="checkbox" checked={showAll} onChange={e => setShowAll(e.target.checked)} className="rounded" />
            Show inactive
          </label>
          <button onClick={openCreate} className="flex items-center gap-2 bg-blue-600 text-white px-4 py-2 rounded-lg hover:bg-blue-700 transition-colors text-sm font-medium">
            <Plus size={16} /> Add Template
          </button>
        </div>
      </div>

      {error && <div className="mb-4 p-3 bg-red-50 text-red-700 rounded-lg text-sm">{error}</div>}

      {loading ? (
        <p className="text-gray-400">Loading...</p>
      ) : (
        <div className="space-y-3">
          {templates.map(t => (
            <div key={t.id} className="bg-white rounded-xl shadow-sm border border-gray-200 p-5 hover:shadow-md transition-shadow">
              <div className="flex items-center justify-between">
                <div className="flex-1">
                  <div className="flex items-center gap-3 mb-1">
                    <h3 className="font-semibold text-gray-900">{t.name}</h3>
                    <span className={`px-2 py-0.5 rounded-full text-xs font-medium ${t.isActive ? 'bg-green-100 text-green-700' : 'bg-gray-100 text-gray-500'}`}>
                      {t.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </div>
                  <div className="flex items-center gap-4 text-sm text-gray-500">
                    <span className="flex items-center gap-1"><Calendar size={14} /> {t.startDate} — {t.endDate}</span>
                    <span>{t.weeksCount} weeks</span>
                    <span>{t.slotsCount} slot{t.slotsCount !== 1 ? 's' : ''}</span>
                  </div>
                </div>
                <div className="flex items-center gap-1">
                  <button onClick={() => openEdit(t)} className="p-2 text-gray-400 hover:text-blue-600"><Pencil size={15} /></button>
                  <button onClick={() => handleDelete(t.id)} className="p-2 text-gray-400 hover:text-red-600"><Trash2 size={15} /></button>
                  <Link to={`/templates/${t.id}`} className="p-2 text-gray-400 hover:text-blue-600"><ChevronRight size={18} /></Link>
                </div>
              </div>
            </div>
          ))}
          {templates.length === 0 && (
            <p className="text-gray-400 text-center py-8">No templates found</p>
          )}
        </div>
      )}

      {/* Modal */}
      {modalOpen && (
        <div className="fixed inset-0 bg-black/40 flex items-center justify-center z-50">
          <div className="bg-white rounded-xl shadow-xl w-full max-w-md p-6">
            <div className="flex items-center justify-between mb-4">
              <h2 className="text-lg font-semibold">{editingId ? 'Edit Template' : 'New Template'}</h2>
              <button onClick={() => setModalOpen(false)} className="text-gray-400 hover:text-gray-600"><X size={20} /></button>
            </div>
            <div className="space-y-3">
              <div>
                <label className="block text-xs font-medium text-gray-600 mb-1">Name *</label>
                <input value={form.name} onChange={e => setForm(f => ({ ...f, name: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Start Date *</label>
                  <input type="date" value={form.startDate} onChange={e => setForm(f => ({ ...f, startDate: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">End Date *</label>
                  <input type="date" value={form.endDate} onChange={e => setForm(f => ({ ...f, endDate: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Weeks Count</label>
                  <input type="number" min={1} max={12} value={form.weeksCount} onChange={e => setForm(f => ({ ...f, weeksCount: +e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">Google Sheet ID</label>
                  <input value={form.googleSheetId} onChange={e => setForm(f => ({ ...f, googleSheetId: e.target.value }))} className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
              </div>
              {editingId && (
                <label className="flex items-center gap-2 text-sm">
                  <input type="checkbox" checked={form.isActive} onChange={e => setForm(f => ({ ...f, isActive: e.target.checked }))} className="rounded" />
                  Active
                </label>
              )}
            </div>
            <div className="flex justify-end gap-2 mt-6">
              <button onClick={() => setModalOpen(false)} className="px-4 py-2 text-sm text-gray-600 hover:text-gray-800">Cancel</button>
              <button onClick={handleSave} disabled={!form.name || !form.startDate || !form.endDate} className="px-4 py-2 bg-blue-600 text-white text-sm rounded-lg hover:bg-blue-700 disabled:opacity-50 disabled:cursor-not-allowed">
                {editingId ? 'Save' : 'Create'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
