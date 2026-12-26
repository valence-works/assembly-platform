using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Work.Migrations
{
    /// <inheritdoc />
    public partial class LimitsAndInterventions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "obstacle",
                schema: "work",
                table: "outcomes",
                newName: "obstacle_text");

            migrationBuilder.AddColumn<decimal>(
                name: "cap",
                schema: "work",
                table: "tasks",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: false,
                defaultValue: 5m);

            migrationBuilder.AddColumn<bool>(
                name: "is_forgiven",
                schema: "work",
                table: "sessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_active_at",
                schema: "work",
                table: "sessions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<decimal>(
                name: "spent",
                schema: "work",
                table: "sessions",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "obstacle_kind",
                schema: "work",
                table: "outcomes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            // The next periodic check replaces this kind with the right one.
            migrationBuilder.Sql("UPDATE work.outcomes SET obstacle_kind = 'AgentStuck' WHERE obstacle_text IS NOT NULL;");

            migrationBuilder.AddColumn<Guid>(
                name: "obstacle_task_id",
                schema: "work",
                table: "outcomes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "planning_cap",
                schema: "work",
                table: "outcomes",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: false,
                defaultValue: 5m);

            migrationBuilder.AddColumn<decimal>(
                name: "rules_lead_may_raise_cap_to",
                schema: "work",
                table: "outcomes",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "rules_spending_cap",
                schema: "work",
                table: "outcomes",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: false,
                defaultValue: 5m);

            migrationBuilder.AddColumn<string>(
                name: "rules_stuck_agent",
                schema: "work",
                table: "outcomes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "AskFounder");

            migrationBuilder.AddColumn<decimal>(
                name: "cap",
                schema: "work",
                table: "decisions",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "task_id",
                schema: "work",
                table: "decisions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "settings",
                schema: "work",
                columns: table => new
                {
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_paused = table.Column<bool>(type: "boolean", nullable: false),
                    rules_lead_may_raise_cap_to = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    rules_spending_cap = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    rules_start_of_work = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    rules_stuck_agent = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_settings", x => x.organization_id);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO work.settings
                    (organization_id, is_paused, rules_spending_cap, rules_start_of_work, rules_stuck_agent)
                SELECT organization_id, false, 5, rules_start_of_work, 'AskFounder' FROM work.organization_rules;
                """);

            migrationBuilder.DropTable(
                name: "organization_rules",
                schema: "work");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cap",
                schema: "work",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "is_forgiven",
                schema: "work",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "last_active_at",
                schema: "work",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "spent",
                schema: "work",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "obstacle_kind",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "obstacle_task_id",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "planning_cap",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "rules_lead_may_raise_cap_to",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "rules_spending_cap",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "rules_stuck_agent",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "cap",
                schema: "work",
                table: "decisions");

            migrationBuilder.DropColumn(
                name: "task_id",
                schema: "work",
                table: "decisions");

            migrationBuilder.RenameColumn(
                name: "obstacle_text",
                schema: "work",
                table: "outcomes",
                newName: "obstacle");

            migrationBuilder.CreateTable(
                name: "organization_rules",
                schema: "work",
                columns: table => new
                {
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rules_start_of_work = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_organization_rules", x => x.organization_id);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO work.organization_rules (organization_id, rules_start_of_work)
                SELECT organization_id, rules_start_of_work FROM work.settings;
                """);

            migrationBuilder.DropTable(
                name: "settings",
                schema: "work");
        }
    }
}
