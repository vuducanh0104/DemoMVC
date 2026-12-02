using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DemoMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddDepartmentAssessments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StudentCode",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DepartmentAssessments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    Category = table.Column<int>(type: "INTEGER", nullable: false),
                    DepartmentCode = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    AdmissionYear = table.Column<int>(type: "INTEGER", nullable: true),
                    StartsAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RegistrationOpensAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RegistrationClosesAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsMandatory = table.Column<bool>(type: "INTEGER", nullable: false),
                    MaximumScore = table.Column<decimal>(type: "TEXT", nullable: false),
                    PassingScore = table.Column<decimal>(type: "TEXT", nullable: false),
                    GradingPolicy = table.Column<int>(type: "INTEGER", nullable: false),
                    RetakeOfAssessmentId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsPublished = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepartmentAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DepartmentAssessments_DepartmentAssessments_RetakeOfAssessmentId",
                        column: x => x.RetakeOfAssessmentId,
                        principalTable: "DepartmentAssessments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DepartmentAssessments_Departments_DepartmentCode",
                        column: x => x.DepartmentCode,
                        principalTable: "Departments",
                        principalColumn: "DepartmentCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssessmentAttempts",
                columns: table => new
                {
                    AssessmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudentCode = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Score = table.Column<decimal>(type: "TEXT", nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentAttempts", x => new { x.AssessmentId, x.StudentCode });
                    table.ForeignKey(
                        name: "FK_AssessmentAttempts_DepartmentAssessments_AssessmentId",
                        column: x => x.AssessmentId,
                        principalTable: "DepartmentAssessments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssessmentAttempts_Student_StudentCode",
                        column: x => x.StudentCode,
                        principalTable: "Student",
                        principalColumn: "StudentCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssessmentRegistrations",
                columns: table => new
                {
                    AssessmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudentCode = table.Column<string>(type: "TEXT", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsCancelled = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentRegistrations", x => new { x.AssessmentId, x.StudentCode });
                    table.ForeignKey(
                        name: "FK_AssessmentRegistrations_DepartmentAssessments_AssessmentId",
                        column: x => x.AssessmentId,
                        principalTable: "DepartmentAssessments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssessmentRegistrations_Student_StudentCode",
                        column: x => x.StudentCode,
                        principalTable: "Student",
                        principalColumn: "StudentCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssessmentRequirements",
                columns: table => new
                {
                    AssessmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    StudentCode = table.Column<string>(type: "TEXT", nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentRequirements", x => new { x.AssessmentId, x.StudentCode });
                    table.ForeignKey(
                        name: "FK_AssessmentRequirements_DepartmentAssessments_AssessmentId",
                        column: x => x.AssessmentId,
                        principalTable: "DepartmentAssessments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssessmentRequirements_Student_StudentCode",
                        column: x => x.StudentCode,
                        principalTable: "Student",
                        principalColumn: "StudentCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_StudentCode",
                table: "AspNetUsers",
                column: "StudentCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentAttempts_StudentCode",
                table: "AssessmentAttempts",
                column: "StudentCode");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentRegistrations_StudentCode",
                table: "AssessmentRegistrations",
                column: "StudentCode");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentRequirements_StudentCode",
                table: "AssessmentRequirements",
                column: "StudentCode");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentAssessments_DepartmentCode",
                table: "DepartmentAssessments",
                column: "DepartmentCode");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentAssessments_RetakeOfAssessmentId",
                table: "DepartmentAssessments",
                column: "RetakeOfAssessmentId");

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Student_StudentCode",
                table: "AspNetUsers",
                column: "StudentCode",
                principalTable: "Student",
                principalColumn: "StudentCode",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_Student_StudentCode",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "AssessmentAttempts");

            migrationBuilder.DropTable(
                name: "AssessmentRegistrations");

            migrationBuilder.DropTable(
                name: "AssessmentRequirements");

            migrationBuilder.DropTable(
                name: "DepartmentAssessments");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_StudentCode",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "StudentCode",
                table: "AspNetUsers");
        }
    }
}
