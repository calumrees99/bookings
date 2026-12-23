using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDiary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "DayEnds",
                table: "BusinessSettings",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "DayStarts",
                table: "BusinessSettings",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<int>(
                name: "FurthestAheadDays",
                table: "BusinessSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SetUpGapMinutes",
                table: "BusinessSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ShortestNoticeMinutes",
                table: "BusinessSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StartEveryMinutes",
                table: "BusinessSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "WorkingDays",
                table: "BusinessSettings",
                type: "nvarchar(70)",
                maxLength: 70,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "BlockedTimes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockedTimes", x => x.Id);
                    table.CheckConstraint("CK_BlockedTimes_EndsAfterStart", "[EndsAt] > [StartsAt]");
                });

            migrationBuilder.UpdateData(
                table: "BusinessSettings",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "DayEnds", "DayStarts", "FurthestAheadDays", "SetUpGapMinutes", "ShortestNoticeMinutes", "StartEveryMinutes", "WorkingDays" },
                values: new object[] { new TimeOnly(17, 0, 0), new TimeOnly(8, 0, 0), 56, 10, 2880, 30, "Monday,Tuesday,Wednesday,Thursday,Friday" });

            migrationBuilder.CreateIndex(
                name: "IX_BlockedTimes_StartsAt",
                table: "BlockedTimes",
                column: "StartsAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BlockedTimes");

            migrationBuilder.DropColumn(
                name: "DayEnds",
                table: "BusinessSettings");

            migrationBuilder.DropColumn(
                name: "DayStarts",
                table: "BusinessSettings");

            migrationBuilder.DropColumn(
                name: "FurthestAheadDays",
                table: "BusinessSettings");

            migrationBuilder.DropColumn(
                name: "SetUpGapMinutes",
                table: "BusinessSettings");

            migrationBuilder.DropColumn(
                name: "ShortestNoticeMinutes",
                table: "BusinessSettings");

            migrationBuilder.DropColumn(
                name: "StartEveryMinutes",
                table: "BusinessSettings");

            migrationBuilder.DropColumn(
                name: "WorkingDays",
                table: "BusinessSettings");
        }
    }
}
