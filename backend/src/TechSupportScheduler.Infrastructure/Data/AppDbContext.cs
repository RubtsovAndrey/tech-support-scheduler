using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.Entities;

namespace TechSupportScheduler.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Station> Stations => Set<Station>();
    public DbSet<GoldenTemplate> GoldenTemplates => Set<GoldenTemplate>();
    public DbSet<TemplateSlot> TemplateSlots => Set<TemplateSlot>();
    public DbSet<EmployeeConstraint> EmployeeConstraints => Set<EmployeeConstraint>();
    public DbSet<Schedule> Schedules => Set<Schedule>();
    public DbSet<ScheduleEntry> ScheduleEntries => Set<ScheduleEntry>();
    public DbSet<WeeklyHourConstraint> WeeklyHourConstraints => Set<WeeklyHourConstraint>();
    public DbSet<SolverLog> SolverLogs => Set<SolverLog>();
    public DbSet<SolverRun> SolverRuns => Set<SolverRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Employee
        modelBuilder.Entity<Employee>(entity =>
        {
            entity.ToTable("employees");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.FirstName).HasColumnName("first_name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.LastName).HasColumnName("last_name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.AllowedRolesJson).HasColumnName("allowed_roles").HasColumnType("json");
            entity.Property(e => e.BrigadesJson).HasColumnName("brigades").HasColumnType("json");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.Property(e => e.TargetDaysPerWeek).HasColumnName("target_days_per_week").HasDefaultValue((byte)4);
            entity.Property(e => e.MaxConsecutiveDays).HasColumnName("max_consecutive_days").HasDefaultValue((byte)4);
            entity.Property(e => e.HasCustomShifts).HasColumnName("has_custom_shifts").HasDefaultValue(false);
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        // Station
        modelBuilder.Entity<Station>(entity =>
        {
            entity.ToTable("stations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.StationType).HasColumnName("station_type")
                .HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.StartType).HasColumnName("start_type")
                .HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.AllowedStartHoursJson).HasColumnName("allowed_start_hours")
                .HasColumnType("json");
            entity.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(e => e.Name).IsUnique();
        });

        // GoldenTemplate
        modelBuilder.Entity<GoldenTemplate>(entity =>
        {
            entity.ToTable("golden_templates");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(e => e.StartDate).HasColumnName("start_date");
            entity.Property(e => e.EndDate).HasColumnName("end_date");
            entity.Property(e => e.WeeksCount).HasColumnName("weeks_count").HasDefaultValue((byte)6);
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.GoogleSheetId).HasColumnName("google_sheet_id").HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        // TemplateSlot
        modelBuilder.Entity<TemplateSlot>(entity =>
        {
            entity.ToTable("template_slots");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TemplateId).HasColumnName("template_id");
            entity.Property(e => e.DayOffset).HasColumnName("day_offset");
            entity.Property(e => e.StationId).HasColumnName("station_id");
            entity.Property(e => e.StartHour).HasColumnName("start_hour");
            entity.Property(e => e.ShiftDurationHours).HasColumnName("shift_duration_hours").HasDefaultValue((byte)10);
            entity.Property(e => e.LunchAtHour).HasColumnName("lunch_at_hour").HasDefaultValue((byte)5);
            entity.Property(e => e.Headcount).HasColumnName("headcount").HasDefaultValue((byte)1);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(e => e.TemplateId);
            entity.HasIndex(e => new { e.TemplateId, e.DayOffset, e.StationId });
            entity.HasOne(e => e.Template).WithMany(t => t.Slots)
                .HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Station).WithMany(s => s.TemplateSlots)
                .HasForeignKey(e => e.StationId).OnDelete(DeleteBehavior.Restrict);
        });

        // EmployeeConstraint
        modelBuilder.Entity<EmployeeConstraint>(entity =>
        {
            entity.ToTable("employee_constraints");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TemplateId).HasColumnName("template_id");
            entity.Property(e => e.EmployeeId).HasColumnName("employee_id");
            entity.Property(e => e.DayOffset).HasColumnName("day_offset");
            entity.Property(e => e.ConstraintType).HasColumnName("constraint_type")
                .HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Reason).HasColumnName("reason").HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(e => new { e.TemplateId, e.EmployeeId, e.DayOffset }).IsUnique();
            entity.HasIndex(e => e.EmployeeId);
            entity.HasOne(e => e.Template).WithMany(t => t.EmployeeConstraints)
                .HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Employee).WithMany(emp => emp.Constraints)
                .HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });

        // WeeklyHourConstraint
        modelBuilder.Entity<WeeklyHourConstraint>(entity =>
        {
            entity.ToTable("weekly_hour_constraints");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.EmployeeId).HasColumnName("employee_id");
            entity.Property(e => e.WeekIndex).HasColumnName("week_index").HasDefaultValue((byte)0);
            entity.Property(e => e.DayOfWeek).HasColumnName("day_of_week");
            entity.Property(e => e.Hour).HasColumnName("hour");
            entity.Property(e => e.ConstraintType).HasColumnName("constraint_type")
                .HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(e => new { e.EmployeeId, e.WeekIndex, e.DayOfWeek, e.Hour }).IsUnique();
            entity.HasOne(e => e.Employee).WithMany(emp => emp.WeeklyHourConstraints)
                .HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });

        // Schedule
        modelBuilder.Entity<Schedule>(entity =>
        {
            entity.ToTable("schedules");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TemplateId).HasColumnName("template_id");
            entity.Property(e => e.Status).HasColumnName("status")
                .HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.SolverDurationMs).HasColumnName("solver_duration_ms");
            entity.Property(e => e.TotalViolations).HasColumnName("total_violations");
            entity.Property(e => e.CoverageScore).HasColumnName("coverage_score").HasPrecision(5, 2);
            entity.Property(e => e.GoogleSheetId).HasColumnName("google_sheet_id").HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.HasIndex(e => e.TemplateId);
            entity.HasOne(e => e.Template).WithMany(t => t.Schedules)
                .HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Cascade);
        });

        // ScheduleEntry
        modelBuilder.Entity<ScheduleEntry>(entity =>
        {
            entity.ToTable("schedule_entries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ScheduleId).HasColumnName("schedule_id");
            entity.Property(e => e.EmployeeId).HasColumnName("employee_id");
            entity.Property(e => e.TemplateSlotId).HasColumnName("template_slot_id");
            entity.Property(e => e.DayOffset).HasColumnName("day_offset");
            entity.Property(e => e.StartHour).HasColumnName("start_hour");
            entity.Property(e => e.StationId).HasColumnName("station_id");
            entity.Property(e => e.ShiftDurationHours).HasColumnName("shift_duration_hours");
            entity.Property(e => e.LunchAtHour).HasColumnName("lunch_at_hour");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(e => e.ScheduleId);
            entity.HasIndex(e => e.EmployeeId);
            entity.HasIndex(e => new { e.ScheduleId, e.DayOffset });
            entity.HasIndex(e => new { e.ScheduleId, e.TemplateSlotId }).IsUnique();
            entity.HasOne(e => e.Schedule).WithMany(s => s.Entries)
                .HasForeignKey(e => e.ScheduleId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Employee).WithMany(emp => emp.ScheduleEntries)
                .HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.TemplateSlot).WithMany(ts => ts.ScheduleEntries)
                .HasForeignKey(e => e.TemplateSlotId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Station).WithMany(s => s.ScheduleEntries)
                .HasForeignKey(e => e.StationId).OnDelete(DeleteBehavior.Restrict);
        });

        // SolverRun
        modelBuilder.Entity<SolverRun>(entity =>
        {
            entity.ToTable("solver_runs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Year).HasColumnName("year");
            entity.Property(e => e.Month).HasColumnName("month");
            entity.Property(e => e.Success).HasColumnName("success");
            entity.Property(e => e.DurationMs).HasColumnName("duration_ms");
            entity.Property(e => e.TotalPenalty).HasColumnName("total_penalty");
            entity.Property(e => e.UnfilledShifts).HasColumnName("unfilled_shifts");
            entity.Property(e => e.TotalShifts).HasColumnName("total_shifts");
            entity.Property(e => e.ResultJson).HasColumnName("result_json").HasColumnType("longtext").IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(e => new { e.Year, e.Month });
        });

        // SolverLog
        modelBuilder.Entity<SolverLog>(entity =>
        {
            entity.ToTable("solver_logs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ScheduleId).HasColumnName("schedule_id");
            entity.Property(e => e.LogLevel).HasColumnName("log_level")
                .HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Category).HasColumnName("category").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Message).HasColumnName("message").HasColumnType("text").IsRequired();
            entity.Property(e => e.EmployeeId).HasColumnName("employee_id");
            entity.Property(e => e.DayOffset).HasColumnName("day_offset");
            entity.Property(e => e.DetailsJson).HasColumnName("details_json").HasColumnType("json");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(e => e.ScheduleId);
            entity.HasIndex(e => new { e.ScheduleId, e.LogLevel });
            entity.HasOne(e => e.Schedule).WithMany(s => s.SolverLogs)
                .HasForeignKey(e => e.ScheduleId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Employee).WithMany()
                .HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
