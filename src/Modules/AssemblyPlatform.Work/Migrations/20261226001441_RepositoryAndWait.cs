using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Work.Migrations
{
    /// <inheritdoc />
    public partial class RepositoryAndWait : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "repository_id",
                schema: "work",
                table: "outcomes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "wait_outcome_id",
                schema: "work",
                table: "outcomes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "wait_reason",
                schema: "work",
                table: "outcomes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "repository_id",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "wait_outcome_id",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "wait_reason",
                schema: "work",
                table: "outcomes");
        }
    }
}
