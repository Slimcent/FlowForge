using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlowForge.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkflowDefinitions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", unicode: false, maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Active = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JobDefinitions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", unicode: false, maxLength: 36, nullable: false),
                    WorkflowDefinitionId = table.Column<string>(type: "varchar(36)", unicode: false, maxLength: 36, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    JobType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Configuration = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobDefinitions", x => x.Id);
                    table.UniqueConstraint("AK_JobDefinitions_WorkflowDefinitionId_Id", x => new { x.WorkflowDefinitionId, x.Id });
                    table.ForeignKey(
                        name: "FK_JobDefinitions_WorkflowDefinitions_WorkflowDefinitionId",
                        column: x => x.WorkflowDefinitionId,
                        principalTable: "WorkflowDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobDependencies",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkflowDefinitionId = table.Column<string>(type: "varchar(36)", unicode: false, maxLength: 36, nullable: false),
                    JobDefinitionId = table.Column<string>(type: "varchar(36)", unicode: false, maxLength: 36, nullable: false),
                    DependsOnJobDefinitionId = table.Column<string>(type: "varchar(36)", unicode: false, maxLength: 36, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobDependencies", x => x.Id);
                    table.CheckConstraint("CK_JobDependencies_NoSelfDependency", "[JobDefinitionId] <> [DependsOnJobDefinitionId]");
                    table.ForeignKey(
                        name: "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_DependsOnJobDefinitionId",
                        columns: x => new { x.WorkflowDefinitionId, x.DependsOnJobDefinitionId },
                        principalTable: "JobDefinitions",
                        principalColumns: new[] { "WorkflowDefinitionId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobDependencies_JobDefinitions_WorkflowDefinitionId_JobDefinitionId",
                        columns: x => new { x.WorkflowDefinitionId, x.JobDefinitionId },
                        principalTable: "JobDefinitions",
                        principalColumns: new[] { "WorkflowDefinitionId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JobDefinitions_WorkflowDefinitionId_Key",
                table: "JobDefinitions",
                columns: new[] { "WorkflowDefinitionId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobDependencies_DependsOnJobDefinitionId",
                table: "JobDependencies",
                column: "DependsOnJobDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_JobDependencies_JobDefinitionId_DependsOnJobDefinitionId",
                table: "JobDependencies",
                columns: new[] { "JobDefinitionId", "DependsOnJobDefinitionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobDependencies_WorkflowDefinitionId_DependsOnJobDefinitionId",
                table: "JobDependencies",
                columns: new[] { "WorkflowDefinitionId", "DependsOnJobDefinitionId" });

            migrationBuilder.CreateIndex(
                name: "IX_JobDependencies_WorkflowDefinitionId_JobDefinitionId",
                table: "JobDependencies",
                columns: new[] { "WorkflowDefinitionId", "JobDefinitionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JobDependencies");

            migrationBuilder.DropTable(
                name: "JobDefinitions");

            migrationBuilder.DropTable(
                name: "WorkflowDefinitions");
        }
    }
}
