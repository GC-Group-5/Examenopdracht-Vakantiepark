using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vakantiepark.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddedDepositDueDateAndTextStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "bank_account_name",
                table: "park_settings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "bank_account_number",
                table: "park_settings",
                type: "character varying(34)",
                maxLength: 34,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "deposit_due_days_before_arrival",
                table: "park_settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "bookings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<DateOnly>(
                name: "deposit_due_date",
                table: "bookings",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.CreateIndex(
                name: "ix_bookings_status",
                table: "bookings",
                column: "status");

            // US-46: #122 stored the status as a number (0 Confirmed, 1 Completed, 2 Cancelled, 3 AwaitingDeposit).
            // The column now holds those numbers as text; turn them into the names, past stays become checked out.
            migrationBuilder.Sql(@"
                UPDATE bookings SET status = CASE
                        WHEN deleted_at IS NOT NULL OR status = '2' THEN 'Cancelled'
                        WHEN status = '3' THEN 'AwaitingDeposit'
                        WHEN departure_date < CURRENT_DATE THEN 'CheckedOut'
                        ELSE 'Confirmed'
                    END;

                UPDATE park_settings
                SET deposit_due_days_before_arrival = 7,
                    bank_account_number = 'NL91 ABNA 0417 1643 00',
                    bank_account_name = 'Vakantiepark D''r op Uut'
                WHERE bank_account_number = '';

                UPDATE bookings SET deposit_due_date = CASE
                        WHEN status <> 'AwaitingDeposit' THEN arrival_date - COALESCE(free_cancellation_days_before_arrival, 30)
                        WHEN arrival_date - COALESCE(free_cancellation_days_before_arrival, 30) <= created_at::date THEN created_at::date
                        ELSE arrival_date - 7
                    END;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Back to the numbers of #122; checked in and out have no number there, so they become Confirmed and Completed.
            migrationBuilder.Sql(@"
                UPDATE bookings SET status = CASE status
                        WHEN 'Cancelled' THEN '2'
                        WHEN 'AwaitingDeposit' THEN '3'
                        WHEN 'CheckedOut' THEN '1'
                        ELSE '0'
                    END;
            ");

            migrationBuilder.DropIndex(
                name: "ix_bookings_status",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "bank_account_name",
                table: "park_settings");

            migrationBuilder.DropColumn(
                name: "bank_account_number",
                table: "park_settings");

            migrationBuilder.DropColumn(
                name: "deposit_due_days_before_arrival",
                table: "park_settings");

            migrationBuilder.DropColumn(
                name: "deposit_due_date",
                table: "bookings");

            migrationBuilder.AlterColumn<int>(
                name: "status",
                table: "bookings",
                type: "integer",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);
        }
    }
}
