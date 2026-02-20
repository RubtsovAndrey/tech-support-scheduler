import { Outlet, Link, useLocation } from 'react-router-dom';
import { LayoutDashboard, Users, Radio, Calendar, ClipboardList, Heart, Palmtree, Bone } from 'lucide-react';

const navItems = [
  { label: 'Dashboard', path: '/', icon: LayoutDashboard },
  { label: 'Employees', path: '/employees', icon: Users },
  { label: 'Stations', path: '/stations', icon: Radio },
  { label: 'Templates', path: '/templates', icon: Calendar },
  { label: 'Wish Schedule', path: '/wish-schedule', icon: Heart },
  { label: 'Vacations', path: '/vacations', icon: Palmtree },
  { label: 'Skeleton', path: '/skeleton', icon: Bone },
  { label: 'Schedule', path: '/schedule', icon: ClipboardList },
];

export default function Layout() {
  const location = useLocation();

  return (
    <div className="min-h-screen bg-gray-50">
      {/* Sidebar */}
      <aside className="fixed top-0 left-0 w-64 h-full bg-white border-r border-gray-200 p-6">
        <h1 className="text-xl font-bold text-blue-600 mb-8">TSS</h1>
        <nav className="space-y-1">
          {navItems.map((item) => {
            const Icon = item.icon;
            const isActive = location.pathname === item.path ||
              (item.path !== '/' && location.pathname.startsWith(item.path));
            return (
              <Link
                key={item.path}
                to={item.path}
                className={`flex items-center gap-3 px-4 py-2.5 rounded-lg text-sm font-medium transition-colors ${
                  isActive
                    ? 'bg-blue-50 text-blue-700'
                    : 'text-gray-600 hover:bg-gray-100 hover:text-gray-900'
                }`}
              >
                <Icon size={18} />
                {item.label}
              </Link>
            );
          })}
        </nav>
      </aside>

      {/* Main content */}
      <main className="ml-64 min-h-screen">
        <Outlet />
      </main>
    </div>
  );
}
