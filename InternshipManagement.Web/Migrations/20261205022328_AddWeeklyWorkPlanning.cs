using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklyWorkPlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "work_change_audits",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    CampaignId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    StudentId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    EntityKind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    EntityId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    ActorId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    ActorName = table.Column<string>(type: "varchar(180)", maxLength: 180, nullable: false),
                    Summary = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    Reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
                    BeforeJson = table.Column<string>(type: "longtext", nullable: true),
                    AfterJson = table.Column<string>(type: "longtext", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_change_audits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_change_audits_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_change_audits_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_change_audits_campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "work_milestones",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    CampaignId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    StudentId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    IsWeeklyPlan = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Title = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "varchar(4000)", maxLength: 4000, nullable: true),
                    ExpectedResult = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    StartsOn = table.Column<DateTime>(type: "date", nullable: false),
                    DueOn = table.Column<DateTime>(type: "date", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    CreatedById = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    UpdatedById = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    WeeklyStartsOn = table.Column<DateTime>(type: "date", nullable: true, computedColumnSql: "CASE WHEN `IsWeeklyPlan` = 1 THEN `StartsOn` ELSE NULL END", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_milestones", x => x.Id);
                    table.CheckConstraint("chk_work_milestone_dates", "`DueOn` >= `StartsOn`");
                    table.ForeignKey(
                        name: "FK_work_milestones_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_milestones_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_milestones_AspNetUsers_UpdatedById",
                        column: x => x.UpdatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_milestones_campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "work_tasks",
                columns: table => new
                {
                    Id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    MilestoneId = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    Title = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "varchar(4000)", maxLength: 4000, nullable: true),
                    ExpectedResult = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    StartsOn = table.Column<DateTime>(type: "date", nullable: false),
                    DueOn = table.Column<DateTime>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    CreatedById = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    UpdatedById = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_tasks", x => x.Id);
                    table.CheckConstraint("chk_work_task_completed", "(`Status` = 'COMPLETED' AND `CompletedAt` IS NOT NULL) OR (`Status` <> 'COMPLETED' AND `CompletedAt` IS NULL)");
                    table.CheckConstraint("chk_work_task_dates", "`DueOn` >= `StartsOn`");
                    table.CheckConstraint("chk_work_task_result", "CHAR_LENGTH(TRIM(`ExpectedResult`)) > 0");
                    table.CheckConstraint("chk_work_task_status", "`Status` IN ('TODO','IN_PROGRESS','PENDING_REVIEW','COMPLETED','CANCELLED')");
                    table.ForeignKey(
                        name: "FK_work_tasks_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_tasks_AspNetUsers_UpdatedById",
                        column: x => x.UpdatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_tasks_work_milestones_MilestoneId",
                        column: x => x.MilestoneId,
                        principalTable: "work_milestones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_work_change_audits_ActorId",
                table: "work_change_audits",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_work_change_audits_CampaignId",
                table: "work_change_audits",
                column: "CampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_work_change_audits_EntityKind_EntityId_CreatedAt",
                table: "work_change_audits",
                columns: new[] { "EntityKind", "EntityId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_work_change_audits_StudentId",
                table: "work_change_audits",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_work_milestones_CampaignId_StudentId_WeeklyStartsOn",
                table: "work_milestones",
                columns: new[] { "CampaignId", "StudentId", "WeeklyStartsOn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_milestones_CreatedById",
                table: "work_milestones",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_work_milestones_StudentId",
                table: "work_milestones",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_work_milestones_UpdatedById",
                table: "work_milestones",
                column: "UpdatedById");

            migrationBuilder.CreateIndex(
                name: "IX_work_tasks_CreatedById",
                table: "work_tasks",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_work_tasks_MilestoneId_Status_DueOn",
                table: "work_tasks",
                columns: new[] { "MilestoneId", "Status", "DueOn" });

            migrationBuilder.CreateIndex(
                name: "IX_work_tasks_UpdatedById",
                table: "work_tasks",
                column: "UpdatedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_change_audits");

            migrationBuilder.DropTable(
                name: "work_tasks");

            migrationBuilder.DropTable(
                name: "work_milestones");
        }
    }
}
