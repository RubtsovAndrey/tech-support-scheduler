import axios from 'axios';
import type {
  HealthCheck,
  EmployeeListDto, EmployeeDetailDto, CreateEmployeeRequest, UpdateEmployeeRequest, SyncEmployeesResponse,
  StationListDto, StationDetailDto, CreateStationRequest, UpdateStationRequest,
  GoldenTemplateListDto, GoldenTemplateDetailDto, CreateGoldenTemplateRequest, UpdateGoldenTemplateRequest,
  TemplateSlotDto, CreateTemplateSlotRequest, UpdateTemplateSlotRequest,
  EmployeeConstraintDto, CreateEmployeeConstraintRequest, UpdateEmployeeConstraintRequest,
  WishScheduleDto,
  WeeklyHourConstraintDto, ToggleWeeklyConstraintRequest, CopyWeekConstraintsRequest,
  VacationScheduleDto,
  SkeletonTemplateDto,
  ExportScheduleRequest,
  ExportScheduleResponse,
  RunSolverRequest,
  SolverResultDto,
  SolverRunListDto,
} from '../types';

const api = axios.create({
  baseURL: '/api',
  headers: { 'Content-Type': 'application/json' },
});

// ── Health ──
export const healthCheck = async (): Promise<HealthCheck> =>
  (await api.get<HealthCheck>('/health')).data;

// ── Employees ──
export const employeesApi = {
  getAll: (activeOnly = true) =>
    api.get<EmployeeListDto[]>('/employees', { params: { activeOnly } }).then(r => r.data),
  getById: (id: number) =>
    api.get<EmployeeDetailDto>(`/employees/${id}`).then(r => r.data),
  create: (data: CreateEmployeeRequest) =>
    api.post<EmployeeDetailDto>('/employees', data).then(r => r.data),
  update: (id: number, data: UpdateEmployeeRequest) =>
    api.put<EmployeeDetailDto>(`/employees/${id}`, data).then(r => r.data),
  archive: (id: number) =>
    api.post(`/employees/${id}/archive`),
  restore: (id: number) =>
    api.post(`/employees/${id}/restore`),
  delete: (id: number) =>
    api.delete(`/employees/${id}`),
  syncFromSheets: () =>
    api.post<SyncEmployeesResponse>('/employees/sync-from-sheets').then(r => r.data),
};

// ── Stations ──
export const stationsApi = {
  getAll: () =>
    api.get<StationListDto[]>('/stations').then(r => r.data),
  getById: (id: number) =>
    api.get<StationDetailDto>(`/stations/${id}`).then(r => r.data),
  create: (data: CreateStationRequest) =>
    api.post<StationDetailDto>('/stations', data).then(r => r.data),
  update: (id: number, data: UpdateStationRequest) =>
    api.put<StationDetailDto>(`/stations/${id}`, data).then(r => r.data),
  delete: (id: number) =>
    api.delete(`/stations/${id}`),
};

// ── Golden Templates ──
export const templatesApi = {
  getAll: (activeOnly = true) =>
    api.get<GoldenTemplateListDto[]>('/goldentemplates', { params: { activeOnly } }).then(r => r.data),
  getById: (id: number) =>
    api.get<GoldenTemplateDetailDto>(`/goldentemplates/${id}`).then(r => r.data),
  create: (data: CreateGoldenTemplateRequest) =>
    api.post<GoldenTemplateDetailDto>('/goldentemplates', data).then(r => r.data),
  update: (id: number, data: UpdateGoldenTemplateRequest) =>
    api.put<GoldenTemplateDetailDto>(`/goldentemplates/${id}`, data).then(r => r.data),
  delete: (id: number) =>
    api.delete(`/goldentemplates/${id}`),
};

// ── Template Slots ──
export const slotsApi = {
  getByTemplate: (templateId: number) =>
    api.get<TemplateSlotDto[]>(`/golden-templates/${templateId}/slots`).then(r => r.data),
  getById: (templateId: number, slotId: number) =>
    api.get<TemplateSlotDto>(`/golden-templates/${templateId}/slots/${slotId}`).then(r => r.data),
  create: (templateId: number, data: CreateTemplateSlotRequest) =>
    api.post<TemplateSlotDto>(`/golden-templates/${templateId}/slots`, data).then(r => r.data),
  bulkCreate: (templateId: number, slots: CreateTemplateSlotRequest[]) =>
    api.post<TemplateSlotDto[]>(`/golden-templates/${templateId}/slots/bulk`, { slots }).then(r => r.data),
  update: (templateId: number, slotId: number, data: UpdateTemplateSlotRequest) =>
    api.put<TemplateSlotDto>(`/golden-templates/${templateId}/slots/${slotId}`, data).then(r => r.data),
  delete: (templateId: number, slotId: number) =>
    api.delete(`/golden-templates/${templateId}/slots/${slotId}`),
};

// ── Employee Constraints ──
export const constraintsApi = {
  getByTemplate: (templateId: number, employeeId?: number) =>
    api.get<EmployeeConstraintDto[]>(`/golden-templates/${templateId}/constraints`, {
      params: employeeId ? { employeeId } : {},
    }).then(r => r.data),
  getById: (templateId: number, constraintId: number) =>
    api.get<EmployeeConstraintDto>(`/golden-templates/${templateId}/constraints/${constraintId}`).then(r => r.data),
  create: (templateId: number, data: CreateEmployeeConstraintRequest) =>
    api.post<EmployeeConstraintDto>(`/golden-templates/${templateId}/constraints`, data).then(r => r.data),
  bulkCreate: (templateId: number, constraints: CreateEmployeeConstraintRequest[]) =>
    api.post<EmployeeConstraintDto[]>(`/golden-templates/${templateId}/constraints/bulk`, { constraints }).then(r => r.data),
  update: (templateId: number, constraintId: number, data: UpdateEmployeeConstraintRequest) =>
    api.put<EmployeeConstraintDto>(`/golden-templates/${templateId}/constraints/${constraintId}`, data).then(r => r.data),
  delete: (templateId: number, constraintId: number) =>
    api.delete(`/golden-templates/${templateId}/constraints/${constraintId}`),
};

// ── Weekly Hour Constraints ──
export const weeklyConstraintsApi = {
  getAll: () =>
    api.get<WeeklyHourConstraintDto[]>('/weekly-constraints').then(r => r.data),
  toggle: (data: ToggleWeeklyConstraintRequest) =>
    api.post<{ constraint: WeeklyHourConstraintDto | null }>('/weekly-constraints/toggle', data).then(r => r.data),
  copyWeek: (data: CopyWeekConstraintsRequest) =>
    api.post<{ copiedConstraints: number }>('/weekly-constraints/copy-week', data).then(r => r.data),
};

// ── Google Sheets ──
export const sheetsApi = {
  getWishSchedule: () =>
    api.get<WishScheduleDto>('/sheets/wish-schedule').then(r => r.data),
  getVacations: () =>
    api.get<VacationScheduleDto>('/sheets/vacations').then(r => r.data),
  getSkeletonTemplate: () =>
    api.get<SkeletonTemplateDto>('/sheets/skeleton-template').then(r => r.data),
  exportSchedule: (data: ExportScheduleRequest) =>
    api.post<ExportScheduleResponse>('/sheets/export-schedule', data).then(r => r.data),
};

// ── Solver ──
export const solverApi = {
  run: (data: RunSolverRequest) =>
    api.post<SolverResultDto>('/solver/run', data, { timeout: 360000 }).then(r => r.data),
  listRuns: (year?: number, month?: number) => {
    const params = new URLSearchParams();
    if (year !== undefined) params.set('year', String(year));
    if (month !== undefined) params.set('month', String(month));
    return api.get<SolverRunListDto[]>(`/solver/runs?${params}`).then(r => r.data);
  },
  getLatest: (year?: number, month?: number) => {
    const params = new URLSearchParams();
    if (year !== undefined) params.set('year', String(year));
    if (month !== undefined) params.set('month', String(month));
    return api.get<SolverResultDto>(`/solver/runs/latest?${params}`).then(r => r.data);
  },
  getRun: (id: number) =>
    api.get<SolverResultDto>(`/solver/runs/${id}`).then(r => r.data),
  deleteRun: (id: number) =>
    api.delete(`/solver/runs/${id}`).then(r => r.data),
};

export default api;
