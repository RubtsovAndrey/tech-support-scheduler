import { BrowserRouter, Routes, Route } from 'react-router-dom';
import Layout from './components/Layout';
import Dashboard from './pages/Dashboard';
import EmployeesPage from './pages/EmployeesPage';
import StationsPage from './pages/StationsPage';
import TemplatesPage from './pages/TemplatesPage';
import TemplateDetailPage from './pages/TemplateDetailPage';
import ConstraintsMatrixPage from './pages/ConstraintsMatrixPage';
import WishSchedulePage from './pages/WishSchedulePage';
import VacationsPage from './pages/VacationsPage';
import SkeletonTemplatePage from './pages/SkeletonTemplatePage';
import SchedulePage from './pages/SchedulePage';

function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<Layout />}>
          <Route path="/" element={<Dashboard />} />
          <Route path="/employees" element={<EmployeesPage />} />
          <Route path="/stations" element={<StationsPage />} />
          <Route path="/templates" element={<TemplatesPage />} />
          <Route path="/templates/:id" element={<TemplateDetailPage />} />
          <Route path="/templates/:id/constraints" element={<ConstraintsMatrixPage />} />
          <Route path="/wish-schedule" element={<WishSchedulePage />} />
          <Route path="/vacations" element={<VacationsPage />} />
          <Route path="/skeleton" element={<SkeletonTemplatePage />} />
          <Route path="/schedule" element={<SchedulePage />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}

export default App;
