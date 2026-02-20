using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechSupportScheduler.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "employees",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    first_name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    last_name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    email = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    target_days_per_week = table.Column<byte>(type: "tinyint unsigned", nullable: false, defaultValue: (byte)4),
                    max_consecutive_days = table.Column<byte>(type: "tinyint unsigned", nullable: false, defaultValue: (byte)4),
                    is_active = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employees", x => x.id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "golden_templates",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    weeks_count = table.Column<byte>(type: "tinyint unsigned", nullable: false, defaultValue: (byte)6),
                    is_active = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: true),
                    google_sheet_id = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_golden_templates", x => x.id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "stations",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    station_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    start_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    allowed_start_hours = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    description = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stations", x => x.id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "employee_constraints",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    employee_id = table.Column<long>(type: "bigint", nullable: false),
                    day_offset = table.Column<short>(type: "smallint", nullable: false),
                    constraint_type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    reason = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employee_constraints", x => x.id);
                    table.ForeignKey(
                        name: "FK_employee_constraints_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_employee_constraints_golden_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "golden_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "schedules",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    solver_duration_ms = table.Column<int>(type: "int", nullable: true),
                    total_violations = table.Column<int>(type: "int", nullable: true),
                    coverage_score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    google_sheet_id = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    completed_at = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedules", x => x.id);
                    table.ForeignKey(
                        name: "FK_schedules_golden_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "golden_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "employee_skills",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    employee_id = table.Column<long>(type: "bigint", nullable: false),
                    station_id = table.Column<long>(type: "bigint", nullable: false),
                    proficiency = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employee_skills", x => x.id);
                    table.ForeignKey(
                        name: "FK_employee_skills_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_employee_skills_stations_station_id",
                        column: x => x.station_id,
                        principalTable: "stations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "template_slots",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    day_offset = table.Column<short>(type: "smallint", nullable: false),
                    station_id = table.Column<long>(type: "bigint", nullable: false),
                    start_hour = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    shift_duration_hours = table.Column<byte>(type: "tinyint unsigned", nullable: false, defaultValue: (byte)10),
                    lunch_at_hour = table.Column<byte>(type: "tinyint unsigned", nullable: false, defaultValue: (byte)5),
                    headcount = table.Column<byte>(type: "tinyint unsigned", nullable: false, defaultValue: (byte)1),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_template_slots", x => x.id);
                    table.ForeignKey(
                        name: "FK_template_slots_golden_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "golden_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_template_slots_stations_station_id",
                        column: x => x.station_id,
                        principalTable: "stations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "solver_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    schedule_id = table.Column<long>(type: "bigint", nullable: false),
                    log_level = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    category = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    message = table.Column<string>(type: "text", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    employee_id = table.Column<long>(type: "bigint", nullable: true),
                    day_offset = table.Column<short>(type: "smallint", nullable: true),
                    details_json = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solver_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_solver_logs_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_solver_logs_schedules_schedule_id",
                        column: x => x.schedule_id,
                        principalTable: "schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "schedule_entries",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    schedule_id = table.Column<long>(type: "bigint", nullable: false),
                    employee_id = table.Column<long>(type: "bigint", nullable: false),
                    template_slot_id = table.Column<long>(type: "bigint", nullable: false),
                    day_offset = table.Column<short>(type: "smallint", nullable: false),
                    start_hour = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    station_id = table.Column<long>(type: "bigint", nullable: false),
                    shift_duration_hours = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    lunch_at_hour = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedule_entries", x => x.id);
                    table.ForeignKey(
                        name: "FK_schedule_entries_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_schedule_entries_schedules_schedule_id",
                        column: x => x.schedule_id,
                        principalTable: "schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_schedule_entries_stations_station_id",
                        column: x => x.station_id,
                        principalTable: "stations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_schedule_entries_template_slots_template_slot_id",
                        column: x => x.template_slot_id,
                        principalTable: "template_slots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_employee_constraints_employee_id",
                table: "employee_constraints",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_constraints_template_id_employee_id_day_offset",
                table: "employee_constraints",
                columns: new[] { "template_id", "employee_id", "day_offset" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employee_skills_employee_id_station_id",
                table: "employee_skills",
                columns: new[] { "employee_id", "station_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employee_skills_station_id",
                table: "employee_skills",
                column: "station_id");

            migrationBuilder.CreateIndex(
                name: "IX_employees_email",
                table: "employees",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_schedule_entries_employee_id",
                table: "schedule_entries",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_entries_schedule_id",
                table: "schedule_entries",
                column: "schedule_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_entries_schedule_id_day_offset",
                table: "schedule_entries",
                columns: new[] { "schedule_id", "day_offset" });

            migrationBuilder.CreateIndex(
                name: "IX_schedule_entries_schedule_id_template_slot_id",
                table: "schedule_entries",
                columns: new[] { "schedule_id", "template_slot_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_schedule_entries_station_id",
                table: "schedule_entries",
                column: "station_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_entries_template_slot_id",
                table: "schedule_entries",
                column: "template_slot_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedules_template_id",
                table: "schedules",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "IX_solver_logs_employee_id",
                table: "solver_logs",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "IX_solver_logs_schedule_id",
                table: "solver_logs",
                column: "schedule_id");

            migrationBuilder.CreateIndex(
                name: "IX_solver_logs_schedule_id_log_level",
                table: "solver_logs",
                columns: new[] { "schedule_id", "log_level" });

            migrationBuilder.CreateIndex(
                name: "IX_stations_name",
                table: "stations",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_template_slots_station_id",
                table: "template_slots",
                column: "station_id");

            migrationBuilder.CreateIndex(
                name: "IX_template_slots_template_id",
                table: "template_slots",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "IX_template_slots_template_id_day_offset_station_id",
                table: "template_slots",
                columns: new[] { "template_id", "day_offset", "station_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "employee_constraints");

            migrationBuilder.DropTable(
                name: "employee_skills");

            migrationBuilder.DropTable(
                name: "schedule_entries");

            migrationBuilder.DropTable(
                name: "solver_logs");

            migrationBuilder.DropTable(
                name: "template_slots");

            migrationBuilder.DropTable(
                name: "employees");

            migrationBuilder.DropTable(
                name: "schedules");

            migrationBuilder.DropTable(
                name: "stations");

            migrationBuilder.DropTable(
                name: "golden_templates");
        }
    }
}
