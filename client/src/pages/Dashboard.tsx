import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Users, Radio, Calendar, ClipboardList } from 'lucide-react';
import { healthCheck, employeesApi, stationsApi, templatesApi } from '../services/api';
import type { HealthCheck } from '../types';

interface Counts { employees: number; stations: number; templates: number; }

export default function Dashboard() {
  const [health, setHealth] = useState<HealthCheck | null>(null);
  const [counts, setCounts] = useState<Counts>({ employees: 0, stations: 0, templates: 0 });
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    healthCheck().then(setHealth).catch(() => setError('Backend is not available'));
    Promise.all([employeesApi.getAll(), stationsApi.getAll(), templatesApi.getAll()])
      .then(([e, s, t]) => setCounts({ employees: e.length, stations: s.length, templates: t.length }))
      .catch(() => {});
  }, []);

  const cards = [
    { title: 'Employees', desc: 'Manage team members and their skills', count: counts.employees, path: '/employees', icon: Users, color: 'blue' },
    { title: 'Stations', desc: 'Chat, Calls, Service work stations', count: counts.stations, path: '/stations', icon: Radio, color: 'purple' },
    { title: 'Templates', desc: '6-week anonymous shift matrix', count: counts.templates, path: '/templates', icon: Calendar, color: 'amber' },
    { title: 'Schedule', desc: 'Generate and view schedules', count: 0, path: '/schedule', icon: ClipboardList, color: 'green' },
  ];

  const colorMap: Record<string, string> = {
    blue: 'text-blue-600 bg-blue-50',
    purple: 'text-purple-600 bg-purple-50',
    amber: 'text-amber-600 bg-amber-50',
    green: 'text-green-600 bg-green-50',
  };

  return (
    <div className="p-8">
      <h1 className="text-3xl font-bold text-gray-900 mb-2">Tech Support Scheduler</h1>
      <p className="text-gray-500 mb-8">Automatic 24/7 schedule planner for support teams</p>

      {/* Status */}
      <div className="bg-white rounded-xl shadow-sm border border-gray-200 p-5 max-w-sm mb-8">
        <h2 className="text-sm font-semibold text-gray-600 uppercase tracking-wider mb-3">System Status</h2>
        {error ? (
          <div className="flex items-center gap-2">
            <span className="w-2.5 h-2.5 rounded-full bg-red-500"></span>
            <span className="text-sm text-red-600">{error}</span>
          </div>
        ) : health ? (
          <div className="space-y-1">
            <div className="flex items-center gap-2">
              <span className="w-2.5 h-2.5 rounded-full bg-green-500 animate-pulse"></span>
              <span className="text-sm font-medium text-green-600">{health.status}</span>
            </div>
            <p className="text-xs text-gray-400">v{health.version} · {new Date(health.timestamp).toLocaleTimeString()}</p>
          </div>
        ) : (
          <p className="text-sm text-gray-400">Connecting...</p>
        )}
      </div>

      {/* Cards */}
      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
        {cards.map(c => {
          const Icon = c.icon;
          return (
            <Link key={c.path} to={c.path} className="bg-white rounded-xl shadow-sm border border-gray-200 p-5 hover:shadow-md transition-all group">
              <div className="flex items-center justify-between mb-3">
                <div className={`p-2 rounded-lg ${colorMap[c.color]}`}><Icon size={20} /></div>
                <span className="text-2xl font-bold text-gray-900">{c.count}</span>
              </div>
              <h3 className="font-semibold text-gray-800 group-hover:text-blue-600 transition-colors">{c.title}</h3>
              <p className="text-xs text-gray-500 mt-1">{c.desc}</p>
            </Link>
          );
        })}
      </div>
    </div>
  );
}
