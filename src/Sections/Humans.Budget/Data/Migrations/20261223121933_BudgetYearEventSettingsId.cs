using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Budget.Data.Migrations
{
    /// <inheritdoc />
    public partial class BudgetYearEventSettingsId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EventSettingsId",
                table: "budget_years",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventSettingsId",
                table: "budget_years");
        }
    }
}
