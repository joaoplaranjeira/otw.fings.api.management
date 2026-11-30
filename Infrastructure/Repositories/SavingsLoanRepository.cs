using Microsoft.EntityFrameworkCore;
using otw.fings.api.management.Infrastructure.Data;
using otw.fings.api.management.Infrastructure.Repositories.Interfaces;

namespace otw.fings.api.management.Infrastructure.Repositories;

public sealed class SavingsLoanRepository(FingsDbContext dbContext) : ISavingsLoanRepository
{
    public async Task<HouseholdRole?> GetMemberRoleAsync(Guid householdId, long userId, CancellationToken cancellationToken) =>
        await dbContext.HouseholdMembers.Where(x => x.HouseholdId == householdId && x.UserId == userId)
            .Select(x => (HouseholdRole?)x.Role).SingleOrDefaultAsync(cancellationToken);

    public async Task AddSavingsAccountAsync(SavingsAccount account, CancellationToken cancellationToken)
    {
        dbContext.SavingsAccounts.Add(account);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<SavingsAccount?> GetSavingsAccountAsync(
        Guid householdId, Guid accountId, bool tracking, CancellationToken cancellationToken)
    {
        var query = dbContext.SavingsAccounts.Include(x => x.Transactions).AsQueryable();
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(x => x.HouseholdId == householdId && x.Id == accountId, cancellationToken);
    }

    public async Task<IReadOnlyList<SavingsAccount>> GetSavingsAccountsAsync(
        Guid householdId, bool includeInactive, CancellationToken cancellationToken) =>
        await dbContext.SavingsAccounts.AsNoTracking().Include(x => x.Transactions)
            .Where(x => x.HouseholdId == householdId && (includeInactive || x.IsActive))
            .OrderBy(x => x.Name).ToListAsync(cancellationToken);

    public async Task AddSavingsTransactionAsync(SavingsTransaction transaction, CancellationToken cancellationToken)
    {
        dbContext.SavingsTransactions.Add(transaction);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task AddLoanAsync(Loan loan, CancellationToken cancellationToken)
    {
        dbContext.Loans.Add(loan);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<Loan?> GetLoanAsync(Guid householdId, Guid loanId, bool tracking, CancellationToken cancellationToken)
    {
        var query = dbContext.Loans.Include(x => x.Payments).AsQueryable();
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(x => x.HouseholdId == householdId && x.Id == loanId, cancellationToken);
    }

    public async Task<IReadOnlyList<Loan>> GetLoansAsync(
        Guid householdId, bool includeClosed, CancellationToken cancellationToken) =>
        await dbContext.Loans.AsNoTracking().Include(x => x.Payments)
            .Where(x => x.HouseholdId == householdId && (includeClosed || x.Status == LoanStatus.Active))
            .OrderBy(x => x.Status).ThenBy(x => x.Name).ToListAsync(cancellationToken);

    public Task<RecurringExpense?> GetRecurringExpenseAsync(
        Guid householdId, Guid recurringExpenseId, CancellationToken cancellationToken) =>
        dbContext.RecurringExpenses.AsNoTracking().SingleOrDefaultAsync(
            x => x.HouseholdId == householdId && x.Id == recurringExpenseId, cancellationToken);

    public Task<bool> IsRecurringExpenseLinkedAsync(
        Guid recurringExpenseId, Guid? exceptLoanId, CancellationToken cancellationToken) =>
        dbContext.Loans.AnyAsync(
            x => x.RecurringExpenseId == recurringExpenseId && (!exceptLoanId.HasValue || x.Id != exceptLoanId.Value),
            cancellationToken);

    public async Task<IReadOnlyList<Expense>> GetUnsyncedRecurringExpensesAsync(
        Loan loan, DateOnly before, CancellationToken cancellationToken) =>
        await dbContext.Expenses.AsNoTracking()
            .Where(x => x.HouseholdId == loan.HouseholdId && x.RecurringExpenseId == loan.RecurringExpenseId
                && x.Origin == ExpenseOrigin.Recurring && x.Status == FinancialRecordStatus.Confirmed
                && x.Date >= loan.StartDate && x.Date < before && x.Amount > 0 && x.LoanPayment == null)
            .OrderBy(x => x.Date).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

    public async Task AddLoanPaymentsAsync(IReadOnlyCollection<LoanPayment> payments, CancellationToken cancellationToken)
    {
        dbContext.LoanPayments.AddRange(payments);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
