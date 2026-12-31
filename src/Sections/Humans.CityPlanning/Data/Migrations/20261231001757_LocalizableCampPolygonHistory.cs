using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.CityPlanning.Data.Migrations
{
    /// <inheritdoc />
    public partial class LocalizableCampPolygonHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsGeneratedNote",
                table: "city_camp_polygon_history",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<Instant>(
                name: "RestoredFrom",
                table: "city_camp_polygon_history",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsGeneratedNote",
                table: "city_camp_polygon_history");

            migrationBuilder.DropColumn(
                name: "RestoredFrom",
                table: "city_camp_polygon_history");
        }
    }
}
