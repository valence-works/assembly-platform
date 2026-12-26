using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class AgentPrograms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "program",
                schema: "organizations",
                table: "agents",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "program",
                schema: "organizations",
                table: "agents");
        }
    }
}
