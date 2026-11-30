namespace otw.fings.api.management.Services.Interfaces;

public interface ISavingsLoanService
{
    Task<SavingsAccountResponse> CreateSavingsAccountAsync(Guid householdId, long userId, CreateSavingsAccountRequest request, CancellationToken cancellationToken);
    Task<SavingsAccountResponse> UpdateSavingsAccountAsync(Guid householdId, Guid accountId, long userId, UpdateSavingsAccountRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<SavingsAccountResponse>> GetSavingsAccountsAsync(Guid householdId, long userId, bool includeInactive, CancellationToken cancellationToken);
    Task<SavingsAccountResponse> GetSavingsAccountAsync(Guid householdId, Guid accountId, long userId, CancellationToken cancellationToken);
    Task<SavingsTransactionResponse> AddSavingsTransactionAsync(Guid householdId, Guid accountId, long userId, CreateSavingsTransactionRequest request, CancellationToken cancellationToken);
    Task<LoanResponse> CreateLoanAsync(Guid householdId, long userId, CreateLoanRequest request, CancellationToken cancellationToken);
    Task<LoanResponse> UpdateLoanAsync(Guid householdId, Guid loanId, long userId, UpdateLoanRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<LoanResponse>> GetLoansAsync(Guid householdId, long userId, bool includeClosed, CancellationToken cancellationToken);
    Task<LoanResponse> GetLoanAsync(Guid householdId, Guid loanId, long userId, CancellationToken cancellationToken);
    Task<LoanPaymentResponse> AddLoanPaymentAsync(Guid householdId, Guid loanId, long userId, CreateLoanPaymentRequest request, CancellationToken cancellationToken);
    Task<LoanPaymentSynchronizationResponse> SynchronizeLoanPaymentsAsync(Guid householdId, Guid loanId, long userId, CancellationToken cancellationToken);
    Task<LoanPaymentPlanResponse> GetLoanPaymentPlanAsync(Guid householdId, Guid loanId, long userId, DateOnly generatedAt, CancellationToken cancellationToken);
}
