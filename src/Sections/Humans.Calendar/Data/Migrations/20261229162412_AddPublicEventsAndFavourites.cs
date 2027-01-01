using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Calendar.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicEventsAndFavourites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "calendar_events",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "calendar_event_favourites",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_calendar_event_favourites", x => new { x.UserId, x.EventId });
                    table.ForeignKey(
                        name: "FK_calendar_event_favourites_calendar_events_EventId",
                        column: x => x.EventId,
                        principalTable: "calendar_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_calendar_event_favourites_EventId",
                table: "calendar_event_favourites",
                column: "EventId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "calendar_event_favourites");

            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "calendar_events");
        }
    }
}
