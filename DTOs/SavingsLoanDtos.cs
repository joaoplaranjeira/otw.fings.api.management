using System.ComponentModel.DataAnnotations;

namespace otw.fings.api.management.DTOs;

public sealed record CreateSavingsAccountRequest(
    [Required, MaxLength(200)] string Name,
    [MaxLength(200)] string? Institution,
    [MaxLength(500)] string? Description,
    decimal InitialBalance = 0,
    DateOnly? InitialBalanceDate = null);

public sealed record UpdateSavingsAccountRequest(
    [Required, MaxLength(200)] string Name,
    [MaxLength(200)] string? Institution,
    [MaxLength(500)] string? Description,
    bool IsActive);

public sealed record CreateSavingsTransactionRequest(
    DateOnly Date,
    decimal Amount,
    SavingsTransactionType Type,
    [MaxLength(500)] string? Description);

public sealed record SavingsTransactionResponse(
    Guid Id, DateOnly Date, decimal Amount, decimal BalanceChange,
    SavingsTransactionType Type, string? Description);

public sealed record SavingsAccountResponse(
    Guid Id, string Name, string? Institution, string? Description,
    decimal Balance, decimal TotalDeposits, decimal TotalInterest,
    decimal TotalWithdrawals, bool IsActive,
    IReadOnlyList<SavingsTransactionResponse> Transactions);

public sealed record CreateLoanRequest(
    [Required, MaxLength(200)] string Name,
    [MaxLength(200)] string? Lender,
    decimal OriginalPrincipal,
    decimal AnnualInterestRate,
    int TermMonths,
    DateOnly StartDate,
    Guid? RecurringExpenseId = null);

public sealed record UpdateLoanRequest(
    [Required, MaxLength(200)] string Name,
    [MaxLength(200)] string? Lender,
    Guid? RecurringExpenseId,
    LoanStatus Status);

public sealed record CreateLoanPaymentRequest(
    DateOnly Date,
    decimal Amount,
    LoanPaymentType Type = LoanPaymentType.RegularPayment,
    [MaxLength(500)] string? Description = null);

public sealed record LoanPaymentResponse(
    Guid Id, Guid? ExpenseId, DateOnly Date, decimal Amount,
    decimal PrincipalAmount, decimal InterestAmount,
    LoanPaymentType Type, string? Description);

public sealed record LoanPaymentSynchronizationResponse(
    int CreatedCount, decimal OutstandingPrincipal, LoanStatus Status,
    IReadOnlyList<LoanPaymentResponse> Payments);

public sealed record LoanResponse(
    Guid Id, string Name, string? Lender, decimal OriginalPrincipal,
    decimal AnnualInterestRate, int TermMonths, DateOnly StartDate,
    decimal OutstandingPrincipal, decimal TotalPrincipalPaid,
    decimal TotalInterestPaid, LoanStatus Status, Guid? RecurringExpenseId,
    IReadOnlyList<LoanPaymentResponse> Payments)
{
    public decimal TotalAccruedInterest { get; init; }
    public decimal OutstandingInterest { get; init; }
}

public sealed record LoanPaymentPlanItemResponse(
    int Number, DateOnly DueDate, decimal OpeningPrincipal, decimal Payment,
    decimal Principal, decimal Interest, decimal ClosingPrincipal);

public sealed record LoanPaymentPlanResponse(
    Guid LoanId, DateOnly GeneratedAt, decimal OutstandingPrincipal,
    decimal EstimatedMonthlyPayment, int RemainingPayments,
    decimal TotalProjectedInterest,
    IReadOnlyList<LoanPaymentPlanItemResponse> Items);
