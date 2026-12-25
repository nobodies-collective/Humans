using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Rideshare.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequireRideshareEventDropYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_rideshare_trips_Year",
                table: "rideshare_trips");

            migrationBuilder.DropIndex(
                name: "IX_rideshare_settings_Year",
                table: "rideshare_settings");

            migrationBuilder.DropIndex(
                name: "IX_rideshare_requests_Year",
                table: "rideshare_requests");

            migrationBuilder.DropColumn(
                name: "Year",
                table: "rideshare_trips");

            migrationBuilder.DropColumn(
                name: "Year",
                table: "rideshare_settings");

            migrationBuilder.DropColumn(
                name: "Year",
                table: "rideshare_requests");

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "rideshare_trips",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "rideshare_settings",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "rideshare_requests",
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
                table: "rideshare_trips",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "rideshare_trips",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "rideshare_settings",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "rideshare_settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "rideshare_requests",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "rideshare_requests",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_rideshare_trips_Year",
                table: "rideshare_trips",
                column: "Year");

            migrationBuilder.CreateIndex(
                name: "IX_rideshare_settings_Year",
                table: "rideshare_settings",
                column: "Year");

            migrationBuilder.CreateIndex(
                name: "IX_rideshare_requests_Year",
                table: "rideshare_requests",
                column: "Year");
        }
    }
}
