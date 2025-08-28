using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STAProject.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueIndexOnApprovedCarbonReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "TaxId",
                table: "ApprovedCarbonReports",
                type: "nvarchar(10)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedCarbonReports_TaxId_ApprovedDate",
                table: "ApprovedCarbonReports",
                columns: new[] { "TaxId", "ApprovedDate" },
                unique: true,
                filter: "[ApprovedDate] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApprovedCarbonReports_TaxId_ApprovedDate",
                table: "ApprovedCarbonReports");

            migrationBuilder.AlterColumn<string>(
                name: "TaxId",
                table: "ApprovedCarbonReports",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(10)");
        }
    }
}
