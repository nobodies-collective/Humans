using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.CityPlanning.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequireCityPlanningEventDropYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_city_settings_Year",
                table: "city_settings");

            migrationBuilder.DropColumn(
                name: "Year",
                table: "city_settings");

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "city_settings",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "city_settings",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "city_settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_city_settings_Year",
                table: "city_settings",
                column: "Year");
        }
    }
}
