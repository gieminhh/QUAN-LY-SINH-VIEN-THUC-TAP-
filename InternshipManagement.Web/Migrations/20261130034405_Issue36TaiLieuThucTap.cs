using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    /// <inheritdoc />
    public partial class Issue36TaiLieuThucTap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tai_lieu_thuc_tap",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    sinh_vien_id = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    loai_tai_lieu = table.Column<int>(type: "int", nullable: false),
                    trang_thai = table.Column<int>(type: "int", nullable: false),
                    ten_file_goc = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    duong_dan_luu = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    ngay_tai = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    nguoi_duyet_id = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    ngay_duyet = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ghi_chu = table.Column<string>(type: "longtext", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tai_lieu_thuc_tap", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tai_lieu_thuc_tap_AspNetUsers_nguoi_duyet_id",
                        column: x => x.nguoi_duyet_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_tai_lieu_thuc_tap_AspNetUsers_sinh_vien_id",
                        column: x => x.sinh_vien_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_tai_lieu_thuc_tap_nguoi_duyet_id",
                table: "tai_lieu_thuc_tap",
                column: "nguoi_duyet_id");

            migrationBuilder.CreateIndex(
                name: "IX_tai_lieu_thuc_tap_sinh_vien_id",
                table: "tai_lieu_thuc_tap",
                column: "sinh_vien_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tai_lieu_thuc_tap");
        }
    }
}
