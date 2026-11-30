namespace otw.fings.api.management.Domain.Entities;

internal sealed record MonthlyBudgetSummary(
    Guid BudgetId, decimal MonthlyAmount, IReadOnlyList<MonthlyBudgetAllocation> Allocations)
{
    public static MonthlyBudgetSummary? Combine(IEnumerable<BudgetPeriod> budgets)
    {
        var periods = budgets.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToArray();
        if (periods.Length == 0) return null;

        return new(
            periods[0].Id,
            periods.Sum(x => x.MonthlyAmount),
            periods.SelectMany(x => x.Allocations)
                .GroupBy(x => x.CategoryId)
                .Select(group => new MonthlyBudgetAllocation(
                    group.Key, group.First().Category?.Name, group.Sum(x => x.MonthlyAmount)))
                .ToArray());
    }
}

internal sealed record MonthlyBudgetAllocation(Guid CategoryId, string? CategoryName, decimal MonthlyAmount);
