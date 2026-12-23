using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEnquiryQuoteAnswers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CeilingOver3Metres",
                table: "Enquiries",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "InBathOrShowerRoom",
                table: "Enquiries",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobCode",
                table: "Enquiries",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PropertyAge",
                table: "Enquiries",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Units",
                table: "Enquiries",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CeilingOver3Metres",
                table: "Enquiries");

            migrationBuilder.DropColumn(
                name: "InBathOrShowerRoom",
                table: "Enquiries");

            migrationBuilder.DropColumn(
                name: "JobCode",
                table: "Enquiries");

            migrationBuilder.DropColumn(
                name: "PropertyAge",
                table: "Enquiries");

            migrationBuilder.DropColumn(
                name: "Units",
                table: "Enquiries");
        }
    }
}
