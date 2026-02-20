// Enums
export type StationType = 'Chat' | 'Calls' | 'Service';
export type BrigadeType = 'MorningService' | 'MorningSub' | 'Day' | 'Evening';
export type StartType = 'Floating' | 'Fixed' | 'Auto';
export type ConstraintType = 'Required' | 'Blocked';
export type ScheduleStatus = 'Pending' | 'Running' | 'Completed' | 'Failed';
export type LogLevel = 'Info' | 'Warning' | 'Error';

// ── Employee DTOs ──
export interface EmployeeListDto {
  id: number;
  firstName: string;
  lastName: string;
  allowedRoles: string[];
  brigades: string[];
  sortOrder: number;
  targetDaysPerWeek: number;
  maxConsecutiveDays: number;
  hasCustomShifts: boolean;
  isActive: boolean;
  createdAt: string;
}

export interface EmployeeDetailDto extends EmployeeListDto {
  updatedAt: string;
}

export interface CreateEmployeeRequest {
  firstName: string;
  lastName: string;
  allowedRoles?: string[];
  brigades?: string[];
  targetDaysPerWeek?: number;
  maxConsecutiveDays?: number;
}

export interface UpdateEmployeeRequest {
  firstName: string;
  lastName: string;
  allowedRoles?: string[];
  brigades?: string[];
  targetDaysPerWeek: number;
  maxConsecutiveDays: number;
  hasCustomShifts: boolean;
  isActive: boolean;
}

export interface SyncEmployeesResponse {
  created: number;
  alreadyExist: number;
  createdNames: string[];
}

// ── Station DTOs ──
export interface StationListDto {
  id: number;
  name: string;
  stationType: string;
  startType: string;
  description?: string;
  createdAt: string;
}

export interface StationDetailDto extends StationListDto {
  allowedStartHours?: number[];
  updatedAt: string;
  templateSlotsCount: number;
}

export interface CreateStationRequest {
  name: string;
  stationType: string;
  startType: string;
  allowedStartHours?: number[];
  description?: string;
}

export interface UpdateStationRequest {
  name: string;
  stationType: string;
  startType: string;
  allowedStartHours?: number[];
  description?: string;
}

// ── GoldenTemplate DTOs ──
export interface GoldenTemplateListDto {
  id: number;
  name: string;
  startDate: string;
  endDate: string;
  weeksCount: number;
  isActive: boolean;
  googleSheetId?: string;
  slotsCount: number;
  createdAt: string;
}

export interface TemplateSlotDto {
  id: number;
  templateId: number;
  dayOffset: number;
  stationId: number;
  stationName: string;
  startHour: number;
  shiftDurationHours: number;
  lunchAtHour: number;
  headcount: number;
  createdAt: string;
}

export interface GoldenTemplateDetailDto extends Omit<GoldenTemplateListDto, 'slotsCount'> {
  updatedAt: string;
  slots: TemplateSlotDto[];
}

export interface CreateGoldenTemplateRequest {
  name: string;
  startDate: string;
  endDate: string;
  weeksCount?: number;
  googleSheetId?: string;
}

export interface UpdateGoldenTemplateRequest {
  name: string;
  startDate: string;
  endDate: string;
  weeksCount: number;
  isActive: boolean;
  googleSheetId?: string;
}

export interface CreateTemplateSlotRequest {
  dayOffset: number;
  stationId: number;
  startHour: number;
  shiftDurationHours?: number;
  lunchAtHour?: number;
  headcount?: number;
}

export interface UpdateTemplateSlotRequest {
  dayOffset: number;
  stationId: number;
  startHour: number;
  shiftDurationHours: number;
  lunchAtHour: number;
  headcount: number;
}

// ── EmployeeConstraint DTOs ──
export interface EmployeeConstraintDto {
  id: number;
  templateId: number;
  employeeId: number;
  employeeFirstName: string;
  employeeLastName: string;
  dayOffset: number;
  constraintType: string;
  reason?: string;
  createdAt: string;
  updatedAt: string;
}

export interface CreateEmployeeConstraintRequest {
  employeeId: number;
  dayOffset: number;
  constraintType: string;
  reason?: string;
}

export interface UpdateEmployeeConstraintRequest {
  constraintType: string;
  reason?: string;
}

// ── Weekly Hour Constraints ──
export interface WeeklyHourConstraintDto {
  id: number;
  employeeId: number;
  weekIndex: number;
  dayOfWeek: number;
  hour: number;
  constraintType: 'Required' | 'Blocked';
}

export interface ToggleWeeklyConstraintRequest {
  employeeId: number;
  weekIndex: number;
  dayOfWeek: number;
  hour: number;
  constraintType: 'Required' | 'Blocked';
}

export interface CopyWeekConstraintsRequest {
  sourceWeek: number;
  targetWeeks: number[];
}

// ── Wish Schedule (Google Sheets) ──
export interface WishScheduleDto {
  employees: WishEmployeeRow[];
  dayNames: string[];
  hoursPerDay: number;
}

export interface WishEmployeeRow {
  name: string;
  canWork: boolean[];
  wantsToWork: boolean[];
}

// ── Skeleton Template (Google Sheets) ──
export interface SkeletonTemplateDto {
  weeks: SkeletonWeek[];
  employeesPerWeek: number;
}

export interface SkeletonWeek {
  weekIndex: number; // 0-5
  rows: SkeletonShiftRow[];
}

export interface SkeletonShiftRow {
  cells: (string | null)[]; // 168 cells, null=empty, "ч","1","с","у"
}

// ── Vacations (Google Sheets) ──
export interface VacationScheduleDto {
  employees: VacationEmployeeRow[];
  year: number;
}

export interface VacationEmployeeRow {
  name: string;
  vacationDates: string[]; // ISO "2026-01-15"
}

// ── Export Schedule ──
export interface ExportScheduleRequest {
  year: number;
  month: number; // 0-based (0=Jan..11=Dec)
  weeks: ExportWeek[];
}

export interface ExportWeek {
  rows: ExportEmployeeRow[];
}

export interface ExportEmployeeRow {
  employeeName: string;
  cells: (string | null)[]; // 168 cells
}

export interface ExportScheduleResponse {
  sheetName: string;
  message: string;
}

// ── Solver ──
export interface RunSolverRequest {
  year: number;
  month: number;
}

export interface SolverResultDto {
  success: boolean;
  durationMs: number;
  totalPenalty: number;
  unfilledShifts: number;
  totalShifts: number;
  totalEmployees: number;
  wishFulfillmentPct: number;
  weeks: SolverWeekResultDto[];
  logs: SolverLogEntryDto[];
  employeeStats: SolverEmployeeStat[];
}

export interface SolverWeekResultDto {
  weekIndex: number;
  rows: SolverEmployeeRowDto[];
}

export interface SolverEmployeeRowDto {
  employeeName: string;
  cells: (string | null)[]; // 168 cells
}

export interface SolverLogEntryDto {
  level: string;
  category: string;
  message: string;
  employeeName?: string;
}

export interface SolverEmployeeStat {
  name: string;
  assignedShifts: number;
  whitePenalty: number;
  bluePenalty: number;
  totalPenalty: number;
  whiteCount: number;
  blueCount: number;
  workDaysPerWeekAvg: number;
  targetDaysPerWeek: number;
  monthlyHours: number;
}

export interface SolverRunListDto {
  id: number;
  year: number;
  month: number;
  success: boolean;
  durationMs: number;
  totalPenalty: number;
  unfilledShifts: number;
  totalShifts: number;
  createdAt: string;
}

// Health check
export interface HealthCheck {
  status: string;
  timestamp: string;
  version: string;
}
