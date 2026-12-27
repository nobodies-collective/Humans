using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.Events.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOpenWindows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SubmissionOverride",
                table: "event_guide_settings",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "event_section_settings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OpensAt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    ClosesAt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    Override = table.Column<bool>(type: "boolean", nullable: true),
                    UpdatedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_section_settings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_section_settings");

            migrationBuilder.DropColumn(
                name: "SubmissionOverride",
                table: "event_guide_settings");
        }
    }
}
