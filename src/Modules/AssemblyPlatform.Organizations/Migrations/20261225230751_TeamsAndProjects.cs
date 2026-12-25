using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssemblyPlatform.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class TeamsAndProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_roles_organizations_organization_id",
                schema: "organizations",
                table: "roles");

            migrationBuilder.AddColumn<Guid>(
                name: "team_id",
                schema: "organizations",
                table: "roles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "teams",
                schema: "organizations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teams", x => x.id);
                    table.UniqueConstraint("ak_teams_organization_id_id", x => new { x.organization_id, x.id });
                    table.ForeignKey(
                        name: "fk_teams_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "organizations",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "projects",
                schema: "organizations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_projects", x => x.id);
                    table.ForeignKey(
                        name: "fk_projects_teams_organization_id_team_id",
                        columns: x => new { x.organization_id, x.team_id },
                        principalSchema: "organizations",
                        principalTable: "teams",
                        principalColumns: new[] { "organization_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            // Existing organizations get the first team and project that a new one starts with.
            migrationBuilder.Sql(
                """
                INSERT INTO organizations.teams (id, organization_id, name)
                SELECT id, id, 'Team' FROM organizations.organizations;

                INSERT INTO organizations.projects (id, organization_id, team_id, name)
                SELECT id, id, id, name FROM organizations.organizations;

                UPDATE organizations.roles SET team_id = organization_id;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "team_id",
                schema: "organizations",
                table: "roles",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_roles_organization_id_team_id",
                schema: "organizations",
                table: "roles",
                columns: new[] { "organization_id", "team_id" });

            migrationBuilder.CreateIndex(
                name: "ix_projects_organization_id_team_id",
                schema: "organizations",
                table: "projects",
                columns: new[] { "organization_id", "team_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_roles_teams_organization_id_team_id",
                schema: "organizations",
                table: "roles",
                columns: new[] { "organization_id", "team_id" },
                principalSchema: "organizations",
                principalTable: "teams",
                principalColumns: new[] { "organization_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_roles_teams_organization_id_team_id",
                schema: "organizations",
                table: "roles");

            migrationBuilder.DropTable(
                name: "projects",
                schema: "organizations");

            migrationBuilder.DropTable(
                name: "teams",
                schema: "organizations");

            migrationBuilder.DropIndex(
                name: "ix_roles_organization_id_team_id",
                schema: "organizations",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "team_id",
                schema: "organizations",
                table: "roles");

            migrationBuilder.AddForeignKey(
                name: "fk_roles_organizations_organization_id",
                schema: "organizations",
                table: "roles",
                column: "organization_id",
                principalSchema: "organizations",
                principalTable: "organizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
