using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Events.Data.Migrations
{
    /// <inheritdoc />
    public partial class DropEventAdminNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdminNotes",
                table: "events");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdminNotes",
                table: "events",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);
        }
    }
}
