using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.Users.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSignupReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_signup_reminder_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    FirstReminderDays = table.Column<int>(type: "integer", nullable: false),
                    SecondReminderDays = table.Column<int>(type: "integer", nullable: false),
                    FinalWarningDays = table.Column<int>(type: "integer", nullable: false),
                    DeletionDays = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_signup_reminder_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "user_signup_reminders",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Stage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SentAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_signup_reminders", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_user_signup_reminders_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_signup_reminder_settings");

            migrationBuilder.DropTable(
                name: "user_signup_reminders");
        }
    }
}
