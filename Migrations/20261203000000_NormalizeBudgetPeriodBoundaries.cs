using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using otw.fings.api.management.Infrastructure.Data;

#nullable disable

namespace otw.fings.api.management.Migrations;

[DbContext(typeof(FingsDbContext))]
[Migration("20261203000000_NormalizeBudgetPeriodBoundaries")]
public sealed class NormalizeBudgetPeriodBoundaries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE `BudgetPeriods`
            SET `StartMonth` = DATE_SUB(`StartMonth`, INTERVAL DAY(`StartMonth`) - 1 DAY),
                `EndMonth` = LAST_DAY(`EndMonth`);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE `BudgetPeriods`
            SET `StartMonth` = DATE_SUB(`StartMonth`, INTERVAL DAY(`StartMonth`) - 1 DAY),
                `EndMonth` = DATE_SUB(`EndMonth`, INTERVAL DAY(`EndMonth`) - 1 DAY);
            """);
    }
}
