using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class TeamLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "lead_id",
                schema: "organizations",
                table: "teams",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_teams_lead_id",
                schema: "organizations",
                table: "teams",
                column: "lead_id");

            migrationBuilder.AddForeignKey(
                name: "fk_teams_agents_lead_id",
                schema: "organizations",
                table: "teams",
                column: "lead_id",
                principalSchema: "organizations",
                principalTable: "agents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_teams_agents_lead_id",
                schema: "organizations",
                table: "teams");

            migrationBuilder.DropIndex(
                name: "ix_teams_lead_id",
                schema: "organizations",
                table: "teams");

            migrationBuilder.DropColumn(
                name: "lead_id",
                schema: "organizations",
                table: "teams");
        }
    }
}
