using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vakantiepark.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddedFacilityOpeningTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "closes_at",
                table: "park_facilities");

            migrationBuilder.DropColumn(
                name: "opens_at",
                table: "park_facilities");

            migrationBuilder.AddColumn<string>(
                name: "extra_rule",
                table: "park_facilities",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "facility_opening_times",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<int>(type: "integer", nullable: false),
                    opens_at = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    closes_at = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_facility_opening_times", x => x.id);
                    table.ForeignKey(
                        name: "fk_facility_opening_times_park_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "park_facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facility_opening_times_facility_id_day",
                table: "facility_opening_times",
                columns: new[] { "facility_id", "day" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "facility_opening_times");

            migrationBuilder.DropColumn(
                name: "extra_rule",
                table: "park_facilities");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "closes_at",
                table: "park_facilities",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "opens_at",
                table: "park_facilities",
                type: "time without time zone",
                nullable: true);
        }
    }
}
