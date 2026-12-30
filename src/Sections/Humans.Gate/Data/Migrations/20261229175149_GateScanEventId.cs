using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Gate.Data.Migrations
{
    /// <inheritdoc />
    public partial class GateScanEventId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EventSettingsId",
                table: "gate_scan_events",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventSettingsId",
                table: "gate_scan_events");
        }
    }
}
