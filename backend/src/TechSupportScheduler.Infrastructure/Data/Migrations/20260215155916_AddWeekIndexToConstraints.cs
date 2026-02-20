using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechSupportScheduler.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWeekIndexToConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Drop ALL old unique indexes on this table (names vary between manual and EF-created)
            migrationBuilder.Sql(@"
                SET @s = (SELECT IF(COUNT(*)>0,
                    CONCAT('ALTER TABLE weekly_hour_constraints DROP INDEX `', INDEX_NAME, '`'),
                    'SELECT 1')
                    FROM INFORMATION_SCHEMA.STATISTICS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'weekly_hour_constraints'
                    AND INDEX_NAME = 'IX_whc_emp_day_hour');
                PREPARE stmt FROM @s; EXECUTE stmt; DEALLOCATE PREPARE stmt;");

            migrationBuilder.Sql(@"
                SET @s = (SELECT IF(COUNT(*)>0,
                    CONCAT('ALTER TABLE weekly_hour_constraints DROP INDEX `', INDEX_NAME, '`'),
                    'SELECT 1')
                    FROM INFORMATION_SCHEMA.STATISTICS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'weekly_hour_constraints'
                    AND INDEX_NAME = 'IX_weekly_hour_constraints_employee_id_day_of_week_hour');
                PREPARE stmt FROM @s; EXECUTE stmt; DEALLOCATE PREPARE stmt;");

            // Add column if it doesn't exist yet (handles partial migration)
            migrationBuilder.Sql(@"
                SET @col_exists = (SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'weekly_hour_constraints'
                    AND COLUMN_NAME = 'week_index');
                SET @s = IF(@col_exists = 0,
                    'ALTER TABLE weekly_hour_constraints ADD COLUMN week_index TINYINT UNSIGNED NOT NULL DEFAULT 0',
                    'SELECT 1');
                PREPARE stmt FROM @s; EXECUTE stmt; DEALLOCATE PREPARE stmt;");

            // Create new index if it doesn't exist yet
            migrationBuilder.Sql(@"
                SET @idx = (SELECT COUNT(*) FROM INFORMATION_SCHEMA.STATISTICS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'weekly_hour_constraints'
                    AND INDEX_NAME = 'IX_weekly_hour_constraints_employee_id_week_index_day_of_week_h~');
                SET @s = IF(@idx = 0,
                    'CREATE UNIQUE INDEX `IX_weekly_hour_constraints_employee_id_week_index_day_of_week_h~` ON weekly_hour_constraints (employee_id, week_index, day_of_week, hour)',
                    'SELECT 1');
                PREPARE stmt FROM @s; EXECUTE stmt; DEALLOCATE PREPARE stmt;");

            // Duplicate existing week-0 constraints to weeks 1-5
            for (byte wi = 1; wi <= 5; wi++)
            {
                migrationBuilder.Sql($@"
                    INSERT IGNORE INTO weekly_hour_constraints (employee_id, week_index, day_of_week, hour, constraint_type, created_at)
                    SELECT employee_id, {wi}, day_of_week, hour, constraint_type, created_at
                    FROM weekly_hour_constraints
                    WHERE week_index = 0");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_weekly_hour_constraints_employee_id_week_index_day_of_week_h~",
                table: "weekly_hour_constraints");

            migrationBuilder.DropColumn(
                name: "week_index",
                table: "weekly_hour_constraints");

            migrationBuilder.CreateIndex(
                name: "IX_weekly_hour_constraints_employee_id_day_of_week_hour",
                table: "weekly_hour_constraints",
                columns: new[] { "employee_id", "day_of_week", "hour" },
                unique: true);
        }
    }
}
