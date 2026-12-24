using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Tickets.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequireParticipationEventDropYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ticket_event_participations_UserId_Year",
                table: "ticket_event_participations");

            migrationBuilder.DropColumn(
                name: "Year",
                table: "ticket_event_participations");

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "ticket_event_participations",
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
                table: "ticket_event_participations",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "ticket_event_participations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ticket_event_participations_UserId_Year",
                table: "ticket_event_participations",
                columns: new[] { "UserId", "Year" });
        }
    }
}
