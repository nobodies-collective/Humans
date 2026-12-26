using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.Tickets.Data.Migrations
{
    /// <inheritdoc />
    public partial class TicketForecasts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ticket_forecast_snapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventSettingsId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<LocalDate>(type: "date", nullable: false),
                    Sold = table.Column<int>(type: "integer", nullable: false),
                    Low = table.Column<int>(type: "integer", nullable: false),
                    High = table.Column<int>(type: "integer", nullable: false),
                    ModelKey = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ticket_forecast_snapshots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ticket_forecasts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventSettingsId = table.Column<Guid>(type: "uuid", nullable: false),
                    OverrideLow = table.Column<int>(type: "integer", nullable: true),
                    OverrideHigh = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ticket_forecasts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ticket_forecast_snapshots_EventSettingsId_Date",
                table: "ticket_forecast_snapshots",
                columns: new[] { "EventSettingsId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ticket_forecasts_EventSettingsId",
                table: "ticket_forecasts",
                column: "EventSettingsId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ticket_forecast_snapshots");

            migrationBuilder.DropTable(
                name: "ticket_forecasts");
        }
    }
}
