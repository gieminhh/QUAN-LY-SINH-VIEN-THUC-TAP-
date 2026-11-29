using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddSupervisionPolicyAndSafeguards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "revision",
                table: "lecturer_campaign_assignments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ActiveStudentId",
                table: "lecturer_campaign_assignments",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true,
                computedColumnSql: "CASE WHEN `status` IN ('ASSIGNED', 'PENDING_EXCEPTION', 'APPROVED_EXCEPTION') THEN `student_user_id` ELSE NULL END",
                stored: true);

            migrationBuilder.CreateTable(
                name: "supervision_assignment_audits",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    AssignmentId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    ActorId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    PreviousLecturerId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    LecturerId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Action = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_supervision_assignment_audits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_supervision_assignment_audits_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_supervision_assignment_audits_lecturer_campaign_assignments_~",
                        column: x => x.AssignmentId,
                        principalTable: "lecturer_campaign_assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "supervision_policies",
                columns: table => new
                {
                    CampaignId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    PreferTopicAuthor = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    RequireSpecialtyMatch = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_supervision_policies", x => x.CampaignId);
                    table.ForeignKey(
                        name: "FK_supervision_policies_campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_lecturer_campaign_assignments_campaign_id_ActiveStudentId",
                table: "lecturer_campaign_assignments",
                columns: new[] { "campaign_id", "ActiveStudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_supervision_assignment_audits_ActorId",
                table: "supervision_assignment_audits",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_supervision_assignment_audits_AssignmentId",
                table: "supervision_assignment_audits",
                column: "AssignmentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "supervision_assignment_audits");

            migrationBuilder.DropTable(
                name: "supervision_policies");

            migrationBuilder.DropIndex(
                name: "IX_lecturer_campaign_assignments_campaign_id_ActiveStudentId",
                table: "lecturer_campaign_assignments");

            migrationBuilder.DropColumn(
                name: "ActiveStudentId",
                table: "lecturer_campaign_assignments");

            migrationBuilder.DropColumn(
                name: "revision",
                table: "lecturer_campaign_assignments");
        }
    }
}
