using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEarlyStart : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EarlyStartAgreedAt",
                table: "Bookings",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EarlyStartWording",
                table: "Bookings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_EarlyStart",
                table: "Bookings",
                sql: "([EarlyStartAgreedAt] IS NULL AND [EarlyStartWording] IS NULL) OR ([EarlyStartAgreedAt] IS NOT NULL AND [EarlyStartWording] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_EarlyStart",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "EarlyStartAgreedAt",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "EarlyStartWording",
                table: "Bookings");
        }
    }
}
