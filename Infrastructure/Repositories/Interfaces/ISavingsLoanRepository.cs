namespace otw.fings.api.management.Infrastructure.Repositories.Interfaces;

public interface ISavingsLoanRepository
{
    Task<HouseholdRole?> GetMemberRoleAsync(Guid householdId, long userId, CancellationToken cancellationToken);
    Task AddSavingsAccountAsync(SavingsAccount account, CancellationToken cancellationToken);
    Task<SavingsAccount?> GetSavingsAccountAsync(Guid householdId, Guid accountId, bool tracking, CancellationToken cancellationToken);
    Task<IReadOnlyList<SavingsAccount>> GetSavingsAccountsAsync(Guid householdId, bool includeInactive, CancellationToken cancellationToken);
    Task AddSavingsTransactionAsync(SavingsTransaction transaction, CancellationToken cancellationToken);
    Task AddLoanAsync(Loan loan, CancellationToken cancellationToken);
    Task<Loan?> GetLoanAsync(Guid householdId, Guid loanId, bool tracking, CancellationToken cancellationToken);
    Task<IReadOnlyList<Loan>> GetLoansAsync(Guid householdId, bool includeClosed, CancellationToken cancellationToken);
    Task<RecurringExpense?> GetRecurringExpenseAsync(Guid householdId, Guid recurringExpenseId, CancellationToken cancellationToken);
    Task<bool> IsRecurringExpenseLinkedAsync(Guid recurringExpenseId, Guid? exceptLoanId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Expense>> GetUnsyncedRecurringExpensesAsync(Loan loan, DateOnly before, CancellationToken cancellationToken);
    Task AddLoanPaymentsAsync(IReadOnlyCollection<LoanPayment> payments, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
