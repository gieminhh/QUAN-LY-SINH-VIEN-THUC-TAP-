using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddReportSimilarity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "similarity_reports",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    CampaignId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    OwnerId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Title = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false),
                    FileName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    Sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    AllowExternalScan = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    PermissionRevision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_similarity_reports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_similarity_reports_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_similarity_reports_campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "report_similarity_scans",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    ReportId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    RequestedById = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    OwnerPermissionRevision = table.Column<int>(type: "int", nullable: false),
                    IsSandbox = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    SimilarityPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SourcesJson = table.Column<string>(type: "longtext", nullable: false),
                    ErrorMessage = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_similarity_scans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_report_similarity_scans_AspNetUsers_RequestedById",
                        column: x => x.RequestedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_similarity_scans_similarity_reports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "similarity_reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "similarity_permission_audits",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ReportId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    ActorId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Allowed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_similarity_permission_audits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_similarity_permission_audits_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_similarity_permission_audits_similarity_reports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "similarity_reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "similarity_report_contents",
                columns: table => new
                {
                    ReportId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    Data = table.Column<byte[]>(type: "longblob", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_similarity_report_contents", x => x.ReportId);
                    table.ForeignKey(
                        name: "FK_similarity_report_contents_similarity_reports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "similarity_reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_report_similarity_scans_ReportId",
                table: "report_similarity_scans",
                column: "ReportId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_report_similarity_scans_RequestedById",
                table: "report_similarity_scans",
                column: "RequestedById");

            migrationBuilder.CreateIndex(
                name: "IX_similarity_permission_audits_ActorId",
                table: "similarity_permission_audits",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_similarity_permission_audits_ReportId",
                table: "similarity_permission_audits",
                column: "ReportId");

            migrationBuilder.CreateIndex(
                name: "IX_similarity_reports_CampaignId_UploadedAt",
                table: "similarity_reports",
                columns: new[] { "CampaignId", "UploadedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_similarity_reports_OwnerId_CampaignId_Sha256",
                table: "similarity_reports",
                columns: new[] { "OwnerId", "CampaignId", "Sha256" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "report_similarity_scans");

            migrationBuilder.DropTable(
                name: "similarity_permission_audits");

            migrationBuilder.DropTable(
                name: "similarity_report_contents");

            migrationBuilder.DropTable(
                name: "similarity_reports");
        }
    }
}
