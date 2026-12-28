using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Holded.Data.Migrations
{
    /// <inheritdoc />
    public partial class HoldedLedgerLineEntryIdKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_holded_ledger_lines_EntryNumber_Line",
                table: "holded_ledger_lines");

            migrationBuilder.CreateIndex(
                name: "IX_holded_ledger_lines_EntryId_Line",
                table: "holded_ledger_lines",
                columns: new[] { "EntryId", "Line" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_holded_ledger_lines_EntryId_Line",
                table: "holded_ledger_lines");

            migrationBuilder.CreateIndex(
                name: "IX_holded_ledger_lines_EntryNumber_Line",
                table: "holded_ledger_lines",
                columns: new[] { "EntryNumber", "Line" },
                unique: true);
        }
    }
}
