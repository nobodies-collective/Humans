using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.Roles.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleRunBooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RunBook",
                table: "role_definitions",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<Instant>(
                name: "RunBookUpdatedAt",
                table: "role_definitions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<LocalDate>(
                name: "LastDay",
                table: "role_assignments",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "role_text_versions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Text = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                    SavedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SavedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_text_versions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_role_text_versions_role_definitions_RoleId",
                        column: x => x.RoleId,
                        principalTable: "role_definitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_role_text_versions_RoleId",
                table: "role_text_versions",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_role_text_versions_SavedByUserId",
                table: "role_text_versions",
                column: "SavedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "role_text_versions");

            migrationBuilder.DropColumn(
                name: "RunBook",
                table: "role_definitions");

            migrationBuilder.DropColumn(
                name: "RunBookUpdatedAt",
                table: "role_definitions");

            migrationBuilder.DropColumn(
                name: "LastDay",
                table: "role_assignments");
        }
    }
}
