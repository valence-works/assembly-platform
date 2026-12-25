using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Work.Migrations
{
    /// <inheritdoc />
    public partial class OutcomeProject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "project_id",
                schema: "work",
                table: "outcomes",
                type: "uuid",
                nullable: true);

            // An organization's first project shares its id.
            migrationBuilder.Sql("UPDATE work.outcomes SET project_id = organization_id;");

            migrationBuilder.AlterColumn<Guid>(
                name: "project_id",
                schema: "work",
                table: "outcomes",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "project_id",
                schema: "work",
                table: "outcomes");
        }
    }
}
