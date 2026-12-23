using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceListsAndVatRegistered : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "VatRegistered",
                table: "BusinessSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "PriceLists",
                columns: table => new
                {
                    Version = table.Column<int>(type: "int", nullable: false),
                    MinimumChargePence = table.Column<long>(type: "bigint", nullable: false),
                    OldPropertyMultiplier = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false),
                    HighCeilingExtraLowPence = table.Column<long>(type: "bigint", nullable: false),
                    HighCeilingExtraHighPence = table.Column<long>(type: "bigint", nullable: false),
                    HighCeilingExtraVisitMinutes = table.Column<int>(type: "int", nullable: false),
                    LongDriveOverMinutes = table.Column<int>(type: "int", nullable: false),
                    LongDriveExtraPence = table.Column<long>(type: "bigint", nullable: false),
                    ServiceAreaLimitMinutes = table.Column<int>(type: "int", nullable: false),
                    VatMultiplier = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceLists", x => x.Version);
                });

            migrationBuilder.CreateTable(
                name: "PricedJobs",
                columns: table => new
                {
                    Version = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UnitName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FirstUnitLowPence = table.Column<long>(type: "bigint", nullable: false),
                    FirstUnitHighPence = table.Column<long>(type: "bigint", nullable: false),
                    ExtraUnitLowPence = table.Column<long>(type: "bigint", nullable: false),
                    ExtraUnitHighPence = table.Column<long>(type: "bigint", nullable: false),
                    FirstVisitMinutes = table.Column<int>(type: "int", nullable: false),
                    ExtraVisitPerUnitMinutes = table.Column<int>(type: "int", nullable: false),
                    MostUnits = table.Column<int>(type: "int", nullable: false),
                    AsksBathroom = table.Column<bool>(type: "bit", nullable: false),
                    AsksHighCeiling = table.Column<bool>(type: "bit", nullable: false),
                    AsksPropertyAge = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PricedJobs", x => new { x.Version, x.Code });
                    table.ForeignKey(
                        name: "FK_PricedJobs_PriceLists_Version",
                        column: x => x.Version,
                        principalTable: "PriceLists",
                        principalColumn: "Version",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "BusinessSettings",
                keyColumn: "Id",
                keyValue: 1,
                column: "VatRegistered",
                value: false);

            migrationBuilder.InsertData(
                table: "PriceLists",
                columns: new[] { "Version", "HighCeilingExtraHighPence", "HighCeilingExtraLowPence", "HighCeilingExtraVisitMinutes", "LongDriveExtraPence", "LongDriveOverMinutes", "MinimumChargePence", "OldPropertyMultiplier", "ServiceAreaLimitMinutes", "VatMultiplier" },
                values: new object[] { 1, 6000L, 3000L, 30, 1500L, 20, 6000L, 1.20m, 40, 1.20m });

            migrationBuilder.InsertData(
                table: "PricedJobs",
                columns: new[] { "Code", "Version", "AsksBathroom", "AsksHighCeiling", "AsksPropertyAge", "Description", "ExtraUnitHighPence", "ExtraUnitLowPence", "ExtraVisitPerUnitMinutes", "FirstUnitHighPence", "FirstUnitLowPence", "FirstVisitMinutes", "MostUnits", "Position", "UnitName" },
                values: new object[,]
                {
                    { "J1", 1, true, true, false, "Replace a light fitting the customer supplies", 6000L, 3500L, 30, 9000L, 5500L, 60, 6, 1, "lights" },
                    { "J2", 1, true, false, true, "Add a double socket to an existing circuit", 15000L, 6000L, 60, 20000L, 9000L, 120, 4, 2, "sockets" },
                    { "J3", 1, true, false, false, "Replace a socket or switch front", 2000L, 1000L, 15, 7500L, 5000L, 60, 10, 3, "fronts" },
                    { "J4", 1, false, false, false, "Electrical safety report, unit is a bedroom", 4000L, 3000L, 30, 17000L, 12500L, 240, 6, 4, "bedrooms" },
                    { "J5", 1, false, false, true, "Replace the consumer unit (fuse box)", 0L, 0L, 0, 80000L, 45000L, 480, 1, 5, "consumer units" },
                    { "J6", 1, false, false, true, "Add an outdoor socket to an existing circuit", 0L, 0L, 0, 30000L, 10000L, 180, 1, 6, "outdoor sockets" },
                    { "J7", 1, false, false, false, "Find a fault, first hour only", 0L, 0L, 0, 11000L, 6000L, 60, 1, 7, "faults" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PricedJobs");

            migrationBuilder.DropTable(
                name: "PriceLists");

            migrationBuilder.DropColumn(
                name: "VatRegistered",
                table: "BusinessSettings");
        }
    }
}
