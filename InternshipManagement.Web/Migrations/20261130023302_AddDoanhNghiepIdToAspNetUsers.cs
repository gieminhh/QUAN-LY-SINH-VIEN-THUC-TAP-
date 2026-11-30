using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace InternshipManagement.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddDoanhNghiepIdToAspNetUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_topic_student_assignments_campaign_id_status",
                table: "topic_student_assignments");

            migrationBuilder.AddColumn<DateTime>(
                name: "adjusted_at",
                table: "topic_student_assignments",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "adjusted_by",
                table: "topic_student_assignments",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "adjustment_reason",
                table: "topic_student_assignments",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<ulong>(
                name: "group_id",
                table: "topic_student_assignments",
                type: "bigint unsigned",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_locked",
                table: "topic_student_assignments",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "topic_assignment_groups",
                columns: table => new
                {
                    id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    topic_id = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    group_name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    is_locked = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_topic_assignment_groups", x => x.id);
                    table.ForeignKey(
                        name: "FK_topic_assignment_groups_topics_topic_id",
                        column: x => x.topic_id,
                        principalTable: "topics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "topic_assignment_histories",
                columns: table => new
                {
                    id = table.Column<ulong>(type: "bigint unsigned", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    assignment_id = table.Column<ulong>(type: "bigint unsigned", nullable: true),
                    topic_id = table.Column<ulong>(type: "bigint unsigned", nullable: false),
                    student_user_id = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    group_id = table.Column<ulong>(type: "bigint unsigned", nullable: true),
                    action = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    changed_by = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    changed_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_topic_assignment_histories", x => x.id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_topic_student_assignments_campaign_id",
                table: "topic_student_assignments",
                column: "campaign_id");

            migrationBuilder.CreateIndex(
                name: "IX_topic_student_assignments_group_id",
                table: "topic_student_assignments",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "IX_topic_assignment_groups_topic_id",
                table: "topic_assignment_groups",
                column: "topic_id");

            migrationBuilder.AddForeignKey(
                name: "FK_topic_student_assignments_topic_assignment_groups_group_id",
                table: "topic_student_assignments",
                column: "group_id",
                principalTable: "topic_assignment_groups",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_topic_student_assignments_topic_assignment_groups_group_id",
                table: "topic_student_assignments");

            migrationBuilder.DropTable(
                name: "topic_assignment_groups");

            migrationBuilder.DropTable(
                name: "topic_assignment_histories");

            migrationBuilder.DropIndex(
                name: "IX_topic_student_assignments_campaign_id",
                table: "topic_student_assignments");

            migrationBuilder.DropIndex(
                name: "IX_topic_student_assignments_group_id",
                table: "topic_student_assignments");

            migrationBuilder.DropColumn(
                name: "adjusted_at",
                table: "topic_student_assignments");

            migrationBuilder.DropColumn(
                name: "adjusted_by",
                table: "topic_student_assignments");

            migrationBuilder.DropColumn(
                name: "adjustment_reason",
                table: "topic_student_assignments");

            migrationBuilder.DropColumn(
                name: "group_id",
                table: "topic_student_assignments");

            migrationBuilder.DropColumn(
                name: "is_locked",
                table: "topic_student_assignments");

            migrationBuilder.CreateIndex(
                name: "IX_topic_student_assignments_campaign_id_status",
                table: "topic_student_assignments",
                columns: new[] { "campaign_id", "status" });
        }
    }
}
