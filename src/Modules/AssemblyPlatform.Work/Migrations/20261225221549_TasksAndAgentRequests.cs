using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Work.Migrations
{
    /// <inheritdoc />
    public partial class TasksAndAgentRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "agent_requests",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    outcome_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    details = table.Column<string>(type: "text", nullable: false),
                    refusal = table.Column<string>(type: "text", nullable: true),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_agent_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tasks",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    outcome_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    check = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tasks", x => x.id);
                    table.ForeignKey(
                        name: "fk_tasks_outcomes_outcome_id",
                        column: x => x.outcome_id,
                        principalSchema: "work",
                        principalTable: "outcomes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_agent_requests_organization_id_outcome_id_answered_at",
                schema: "work",
                table: "agent_requests",
                columns: new[] { "organization_id", "outcome_id", "answered_at" });

            migrationBuilder.CreateIndex(
                name: "ix_tasks_outcome_id_position",
                schema: "work",
                table: "tasks",
                columns: new[] { "outcome_id", "position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "agent_requests",
                schema: "work");

            migrationBuilder.DropTable(
                name: "tasks",
                schema: "work");
        }
    }
}
