using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEstimates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Estimates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    JobDescription = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UnitName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Units = table.Column<int>(type: "int", nullable: false),
                    InBathOrShowerRoom = table.Column<bool>(type: "bit", nullable: false),
                    CeilingOver3Metres = table.Column<bool>(type: "bit", nullable: false),
                    PropertyAge = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Postcode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    LowPence = table.Column<long>(type: "bigint", nullable: false),
                    HighPence = table.Column<long>(type: "bigint", nullable: false),
                    VisitMinutes = table.Column<int>(type: "int", nullable: false),
                    VatIncluded = table.Column<bool>(type: "bit", nullable: false),
                    PriceListVersion = table.Column<int>(type: "int", nullable: false),
                    MadeAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Estimates", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Estimates");
        }
    }
}
