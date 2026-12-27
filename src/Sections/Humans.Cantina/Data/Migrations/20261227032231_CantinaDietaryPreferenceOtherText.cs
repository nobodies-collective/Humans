using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Humans.Cantina.Data.Migrations
{
    /// <inheritdoc />
    public partial class CantinaDietaryPreferenceOtherText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DietaryPreferenceOtherText",
                table: "cantina_dietary_profiles",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DietaryPreferenceOtherText",
                table: "cantina_dietary_profiles");
        }
    }
}
