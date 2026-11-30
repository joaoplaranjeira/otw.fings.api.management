using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace otw.fings.api.management.Migrations
{
    /// <inheritdoc />
    public partial class AddPrimaryBudgetAndExpenseBudget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PrimaryBudgetId",
                table: "Households",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BudgetPeriodId",
                table: "Expenses",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Households_PrimaryBudgetId",
                table: "Households",
                column: "PrimaryBudgetId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_BudgetPeriodId",
                table: "Expenses",
                column: "BudgetPeriodId");

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_BudgetPeriods_BudgetPeriodId",
                table: "Expenses",
                column: "BudgetPeriodId",
                principalTable: "BudgetPeriods",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Households_BudgetPeriods_PrimaryBudgetId",
                table: "Households",
                column: "PrimaryBudgetId",
                principalTable: "BudgetPeriods",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_BudgetPeriods_BudgetPeriodId",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Households_BudgetPeriods_PrimaryBudgetId",
                table: "Households");

            migrationBuilder.DropIndex(
                name: "IX_Households_PrimaryBudgetId",
                table: "Households");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_BudgetPeriodId",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "PrimaryBudgetId",
                table: "Households");

            migrationBuilder.DropColumn(
                name: "BudgetPeriodId",
                table: "Expenses");
        }
    }
}
