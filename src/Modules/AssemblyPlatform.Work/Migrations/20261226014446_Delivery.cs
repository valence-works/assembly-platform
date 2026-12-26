using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Work.Migrations
{
    /// <inheritdoc />
    public partial class Delivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "rules_merging",
                schema: "work",
                table: "settings",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "ByFounder");

            migrationBuilder.AddColumn<string>(
                name: "delivery_branch",
                schema: "work",
                table: "outcomes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_commit",
                schema: "work",
                table: "outcomes",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_problem",
                schema: "work",
                table: "outcomes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "delivery_pull_request_number",
                schema: "work",
                table: "outcomes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_pull_request_url",
                schema: "work",
                table: "outcomes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery_state",
                schema: "work",
                table: "outcomes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "merged_at",
                schema: "work",
                table: "outcomes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rules_merging",
                schema: "work",
                table: "outcomes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "ByFounder");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "rules_merging",
                schema: "work",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "delivery_branch",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "delivery_commit",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "delivery_problem",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "delivery_pull_request_number",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "delivery_pull_request_url",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "delivery_state",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "merged_at",
                schema: "work",
                table: "outcomes");

            migrationBuilder.DropColumn(
                name: "rules_merging",
                schema: "work",
                table: "outcomes");
        }
    }
}
