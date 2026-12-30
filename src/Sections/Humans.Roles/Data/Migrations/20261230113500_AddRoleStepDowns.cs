using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.Roles.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleStepDowns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "role_step_downs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    StopsOn = table.Column<LocalDate>(type: "date", nullable: false),
                    FreedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    SuggestedUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    InProgress = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    WhereThingsAre = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    WhoToTalkTo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    WishIdKnown = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    NoteFinishedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    TalkDeclinedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: true),
                    RemindersSent = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_step_downs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_role_step_downs_role_definitions_RoleId",
                        column: x => x.RoleId,
                        principalTable: "role_definitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_role_step_downs_RoleId",
                table: "role_step_downs",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_role_step_downs_UserId",
                table: "role_step_downs",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "role_step_downs");
        }
    }
}
