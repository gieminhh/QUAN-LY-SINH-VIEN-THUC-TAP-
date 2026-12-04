using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddAssignmentChangeRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "assignment_change_requests",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    CampaignId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    StudentId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Kind = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    SourceId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    PreviousValueId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    TargetValueId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    TargetGroupId = table.Column<ulong>(type: "bigint unsigned", nullable: true),
                    PreviousLabel = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false),
                    TargetLabel = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false),
                    Reason = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    BeforeSnapshot = table.Column<string>(type: "longtext", nullable: false),
                    AfterSnapshot = table.Column<string>(type: "longtext", nullable: true),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ReviewedById = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    ReviewComment = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EffectiveAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PendingStudentId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true, computedColumnSql: "CASE WHEN `Status` = 'PENDING' THEN `StudentId` ELSE NULL END", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assignment_change_requests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assignment_change_requests_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assignment_change_requests_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assignment_change_requests_campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "assignment_change_documents",
                columns: table => new
                {
                    RequestId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    FileName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    Data = table.Column<byte[]>(type: "longblob", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assignment_change_documents", x => x.RequestId);
                    table.ForeignKey(
                        name: "FK_assignment_change_documents_assignment_change_requests_Reque~",
                        column: x => x.RequestId,
                        principalTable: "assignment_change_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "assignment_change_events",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    RequestId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    Action = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    ActorId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    ActorName = table.Column<string>(type: "varchar(180)", maxLength: 180, nullable: false),
                    Comment = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assignment_change_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assignment_change_events_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assignment_change_events_assignment_change_requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "assignment_change_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_assignment_change_events_ActorId",
                table: "assignment_change_events",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_assignment_change_events_RequestId",
                table: "assignment_change_events",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_assignment_change_requests_CampaignId_Kind_PendingStudentId",
                table: "assignment_change_requests",
                columns: new[] { "CampaignId", "Kind", "PendingStudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_assignment_change_requests_CampaignId_Status",
                table: "assignment_change_requests",
                columns: new[] { "CampaignId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_assignment_change_requests_ReviewedById",
                table: "assignment_change_requests",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_assignment_change_requests_StudentId_SubmittedAt",
                table: "assignment_change_requests",
                columns: new[] { "StudentId", "SubmittedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assignment_change_documents");

            migrationBuilder.DropTable(
                name: "assignment_change_events");

            migrationBuilder.DropTable(
                name: "assignment_change_requests");
        }
    }
}
