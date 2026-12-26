using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Work.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryMayPass : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "delivery_may_pass",
                schema: "work",
                table: "outcomes",
                type: "boolean",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE work.outcomes SET delivery_may_pass = false WHERE delivery_state IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "delivery_may_pass",
                schema: "work",
                table: "outcomes");
        }
    }
}
