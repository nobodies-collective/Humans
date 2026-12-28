using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Containers.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequirePlacementEventDropYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_container_placements",
                table: "container_placements");

            migrationBuilder.DropIndex(
                name: "IX_container_placements_Year",
                table: "container_placements");

            migrationBuilder.DropColumn(
                name: "Year",
                table: "container_placements");

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "container_placements",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_container_placements",
                table: "container_placements",
                columns: new[] { "ContainerId", "EventSettingsId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_container_placements",
                table: "container_placements");

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "container_placements",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "container_placements",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_container_placements",
                table: "container_placements",
                columns: new[] { "ContainerId", "Year" });

            migrationBuilder.CreateIndex(
                name: "IX_container_placements_Year",
                table: "container_placements",
                column: "Year");
        }
    }
}
