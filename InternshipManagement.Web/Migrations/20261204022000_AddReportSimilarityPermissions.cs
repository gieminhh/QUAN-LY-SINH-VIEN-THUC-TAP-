using InternshipManagement.Web.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261204022000_AddReportSimilarityPermissions")]
    public partial class AddReportSimilarityPermissions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "noi_dung_sha256",
                table: "tai_lieu_thuc_tap",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "cho_phep_doi_chieu",
                table: "tai_lieu_thuc_tap",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "noi_dung_sha256",
                table: "tai_lieu_thuc_tap");

            migrationBuilder.DropColumn(
                name: "cho_phep_doi_chieu",
                table: "tai_lieu_thuc_tap");
        }
    }
}
