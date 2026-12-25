using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.Email.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNewsletterSignups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "email_newsletter_signups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Categories = table.Column<string[]>(type: "text[]", nullable: false),
                    RequestedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    RequestIpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    RequestUserAgent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ConfirmedAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    ConfirmIpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    ConfirmUserAgent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_email_newsletter_signups", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_email_newsletter_signups_UserId",
                table: "email_newsletter_signups",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "email_newsletter_signups");
        }
    }
}
