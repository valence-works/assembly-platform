using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Work.Migrations
{
    /// <inheritdoc />
    public partial class FounderDecisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "result_commit",
                schema: "work",
                table: "outcomes",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rules_start_of_work",
                schema: "work",
                table: "outcomes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "AfterApproval");

            migrationBuilder.Sql("UPDATE work.outcomes SET state = 'InProgress' WHERE state = 'Planned';");

            migrationBuilder.CreateTable(
                name: "decisions",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    outcome_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    words = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    commit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_decisions_outcomes_outcome_id",
                        column: x => x.outcome_id,
                        principalSchema: "work",
                        principalTable: "outcomes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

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

            migrationBuilder.CreateIndex(
                name: "ix_decisions_outcome_id",
                schema: "work",
                table: "decisions",
                column: "outcome_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE work.outcomes SET state = 'Planned' WHERE state = 'InProgress';");

            migrationBuilder.DropTable(
                name: "decisions",
                schema: "work");

            migrationBuilder.DropTable(
                name: "organization_rules",
                schema: "work");

            migrationBuilder.DropColumn(
                name: "result_commit",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "rules_start_of_work",
                schema: "work",
                table: "outcomes");
        }
    }
}
