using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Grants.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequireGrantProgramEventDropYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Year",
                table: "grant_programs");

            migrationBuilder.AlterColumn<Guid>(
                name: "EventSettingsId",
                table: "grant_programs",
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
                table: "grant_programs",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Year",
                table: "grant_programs",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
