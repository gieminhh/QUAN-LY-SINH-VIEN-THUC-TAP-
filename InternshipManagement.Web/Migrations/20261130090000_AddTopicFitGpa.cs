using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace InternshipManagement.Web.Migrations;

public partial class AddTopicFitGpa : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(name: "gpa4", table: "AspNetUsers", type: "decimal(3,2)", precision: 3, scale: 2, nullable: true);
        migrationBuilder.AddColumn<decimal>(name: "recommended_gpa4", table: "topics", type: "decimal(3,2)", precision: 3, scale: 2, nullable: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "gpa4", table: "AspNetUsers");
        migrationBuilder.DropColumn(name: "recommended_gpa4", table: "topics");
    }
}
