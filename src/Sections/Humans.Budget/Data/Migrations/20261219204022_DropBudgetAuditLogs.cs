using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;

#nullable disable

namespace Humans.Budget.Data.Migrations
{
    /// <inheritdoc />
    public partial class DropBudgetAuditLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "budget_audit_logs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "budget_audit_logs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BudgetYearId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FieldName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NewValue = table.Column<string>(type: "text", nullable: true),
                    OccurredAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false),
                    OldValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_budget_audit_logs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_budget_audit_logs_budget_years_BudgetYearId",
                        column: x => x.BudgetYearId,
                        principalTable: "budget_years",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_budget_audit_logs_ActorUserId",
                table: "budget_audit_logs",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_budget_audit_logs_BudgetYearId",
                table: "budget_audit_logs",
                column: "BudgetYearId");

            migrationBuilder.CreateIndex(
                name: "IX_budget_audit_logs_EntityType_EntityId",
                table: "budget_audit_logs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_budget_audit_logs_OccurredAt",
                table: "budget_audit_logs",
                column: "OccurredAt");
        }
    }
}
