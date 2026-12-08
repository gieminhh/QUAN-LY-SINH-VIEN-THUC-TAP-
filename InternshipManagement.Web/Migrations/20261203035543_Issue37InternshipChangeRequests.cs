using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    /// <inheritdoc />
    public partial class Issue37InternshipChangeRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "internship_change_requests",
                columns: table => new
                {
                    id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    campaign_id = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    student_user_id = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    change_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    source_id = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    old_value_id = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    requested_value_id = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    old_value_snapshot = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    requested_value_snapshot = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    reason = table.Column<string>(type: "longtext", nullable: false),
                    original_file_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    stored_file_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    content_type = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    file_size = table.Column<long>(type: "bigint", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    pending_source_key = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true),
                    reviewer_comment = table.Column<string>(type: "longtext", nullable: true),
                    reviewed_by_user_id = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    effective_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_internship_change_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_internship_change_requests_AspNetUsers_reviewed_by_user_id",
                        column: x => x.reviewed_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_internship_change_requests_AspNetUsers_student_user_id",
                        column: x => x.student_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_internship_change_requests_campaigns_campaign_id",
                        column: x => x.campaign_id,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_internship_change_requests_campaign_id_status",
                table: "internship_change_requests",
                columns: new[] { "campaign_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_internship_change_requests_change_type_source_id_status",
                table: "internship_change_requests",
                columns: new[] { "change_type", "source_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_internship_change_requests_pending_source_key",
                table: "internship_change_requests",
                column: "pending_source_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_internship_change_requests_reviewed_by_user_id",
                table: "internship_change_requests",
                column: "reviewed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_internship_change_requests_student_user_id_created_at",
                table: "internship_change_requests",
                columns: new[] { "student_user_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "internship_change_requests");
        }
    }
}
