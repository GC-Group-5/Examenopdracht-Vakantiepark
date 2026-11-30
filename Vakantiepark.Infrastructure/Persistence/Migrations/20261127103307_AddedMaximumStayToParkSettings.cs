using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vakantiepark.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddedMaximumStayToParkSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "high_season_maximum_nights",
                table: "park_settings",
                type: "integer",
                nullable: false,
                defaultValue: 21);

            migrationBuilder.AddColumn<int>(
                name: "maximum_nights",
                table: "park_settings",
                type: "integer",
                nullable: false,
                defaultValue: 42);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "high_season_maximum_nights",
                table: "park_settings");

            migrationBuilder.DropColumn(
                name: "maximum_nights",
                table: "park_settings");
        }
    }
}
