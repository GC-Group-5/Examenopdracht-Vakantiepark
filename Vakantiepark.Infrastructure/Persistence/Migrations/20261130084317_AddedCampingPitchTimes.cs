using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vakantiepark.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddedCampingPitchTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "camping_arrival_time",
                table: "park_settings",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(13, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "camping_departure_time",
                table: "park_settings",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(11, 0, 0));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "camping_arrival_time",
                table: "park_settings");

            migrationBuilder.DropColumn(
                name: "camping_departure_time",
                table: "park_settings");
        }
    }
}
