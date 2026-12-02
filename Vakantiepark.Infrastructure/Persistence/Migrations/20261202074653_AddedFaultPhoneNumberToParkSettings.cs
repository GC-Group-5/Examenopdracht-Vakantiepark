using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vakantiepark.Infrastructure.Persistence.Migrations
{
    
    public partial class AddedFaultPhoneNumberToParkSettings : Migration
    {
        
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "fault_phone_number",
                table: "park_settings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "06 12345678");
        }

        
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "fault_phone_number",
                table: "park_settings");
        }
    }
}
