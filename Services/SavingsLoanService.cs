using otw.fings.api.management.Infrastructure.Repositories.Interfaces;
using otw.fings.api.management.Services.Interfaces;

namespace otw.fings.api.management.Services;

public sealed class SavingsLoanService(ISavingsLoanRepository repository, TimeProvider? timeProvider = null) : ISavingsLoanService
{
    public async Task<SavingsAccountResponse> CreateSavingsAccountAsync(
        Guid householdId, long userId, CreateSavingsAccountRequest request, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, true, cancellationToken);
        if (request.InitialBalance < 0) throw new ValidationException("O saldo inicial não pode ser negativo.");
        var account = new SavingsAccount
        {
            HouseholdId = householdId,
            Name = Required(request.Name, "O nome da conta poupança é obrigatório."),
            Institution = Optional(request.Institution),
            Description = Optional(request.Description)
        };
        if (request.InitialBalance > 0)
        {
            account.Transactions.Add(new SavingsTransaction
            {
                SavingsAccountId = account.Id,
                Date = request.InitialBalanceDate ?? TodayInLisbon(),
                Amount = request.InitialBalance,
                Type = SavingsTransactionType.InitialDeposit,
                Description = "Saldo inicial"
            });
        }
        await repository.AddSavingsAccountAsync(account, cancellationToken);
        return Map(account);
    }

    public async Task<SavingsAccountResponse> UpdateSavingsAccountAsync(
        Guid householdId, Guid accountId, long userId, UpdateSavingsAccountRequest request, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, true, cancellationToken);
        var account = await GetAccountAsync(householdId, accountId, true, cancellationToken);
        account.Name = Required(request.Name, "O nome da conta poupança é obrigatório.");
        account.Institution = Optional(request.Institution);
        account.Description = Optional(request.Description);
        account.IsActive = request.IsActive;
        await repository.SaveChangesAsync(cancellationToken);
        return Map(account);
    }

    public async Task<IReadOnlyList<SavingsAccountResponse>> GetSavingsAccountsAsync(
        Guid householdId, long userId, bool includeInactive, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, false, cancellationToken);
        return (await repository.GetSavingsAccountsAsync(householdId, includeInactive, cancellationToken)).Select(Map).ToArray();
    }

    public async Task<SavingsAccountResponse> GetSavingsAccountAsync(
        Guid householdId, Guid accountId, long userId, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, false, cancellationToken);
        return Map(await GetAccountAsync(householdId, accountId, false, cancellationToken));
    }

    public async Task<SavingsTransactionResponse> AddSavingsTransactionAsync(
        Guid householdId, Guid accountId, long userId, CreateSavingsTransactionRequest request, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, true, cancellationToken);
        if (request.Amount <= 0) throw new ValidationException("O valor do movimento deve ser superior a zero.");
        if (!Enum.IsDefined(request.Type) || request.Type == SavingsTransactionType.InitialDeposit)
        {
            throw new ValidationException("O tipo de movimento de poupança não é válido.");
        }
        var account = await GetAccountAsync(householdId, accountId, true, cancellationToken);
        if (!account.IsActive) throw new ConflictException("A conta poupança está inativa.");
        var balanceChange = SignedAmount(request.Type, request.Amount);
        if (balanceChange < 0 && Balance(account) + balanceChange < 0)
        {
            throw new ValidationException("O movimento deixaria a conta poupança com saldo negativo.");
        }
        var transaction = new SavingsTransaction
        {
            SavingsAccountId = account.Id,
            Date = request.Date,
            Amount = request.Amount,
            Type = request.Type,
            Description = Optional(request.Description)
        };
        await repository.AddSavingsTransactionAsync(transaction, cancellationToken);
        return Map(transaction);
    }

    public async Task<LoanResponse> CreateLoanAsync(
        Guid householdId, long userId, CreateLoanRequest request, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, true, cancellationToken);
        ValidateLoanTerms(request.OriginalPrincipal, request.AnnualInterestRate, request.TermMonths);
        await ValidateRecurringExpenseAsync(householdId, request.RecurringExpenseId, null, cancellationToken);
        var loan = new Loan
        {
            HouseholdId = householdId,
            Name = Required(request.Name, "O nome do empréstimo é obrigatório."),
            Lender = Optional(request.Lender),
            OriginalPrincipal = request.OriginalPrincipal,
            AnnualInterestRate = request.AnnualInterestRate,
            TermMonths = request.TermMonths,
            StartDate = request.StartDate,
            RecurringExpenseId = request.RecurringExpenseId
        };
        await repository.AddLoanAsync(loan, cancellationToken);
        return Map(loan, TodayInLisbon());
    }

    public async Task<LoanResponse> UpdateLoanAsync(
        Guid householdId, Guid loanId, long userId, UpdateLoanRequest request, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, true, cancellationToken);
        if (!Enum.IsDefined(request.Status)) throw new ValidationException("O estado do empréstimo não é válido.");
        var loan = await GetLoanAsync(householdId, loanId, true, cancellationToken);
        await ValidateRecurringExpenseAsync(householdId, request.RecurringExpenseId, loanId, cancellationToken);
        if (request.Status == LoanStatus.Paid && LoanCalculator.OutstandingPrincipal(loan) > 0)
        {
            throw new ValidationException("Um empréstimo com capital em dívida não pode ser marcado como liquidado.");
        }
        loan.Name = Required(request.Name, "O nome do empréstimo é obrigatório.");
        loan.Lender = Optional(request.Lender);
        loan.RecurringExpenseId = request.RecurringExpenseId;
        loan.Status = request.Status;
        loan.PaymentRevision++;
        await repository.SaveChangesAsync(cancellationToken);
        return Map(loan, TodayInLisbon());
    }

    public async Task<IReadOnlyList<LoanResponse>> GetLoansAsync(
        Guid householdId, long userId, bool includeClosed, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, false, cancellationToken);
        var today = TodayInLisbon();
        return (await repository.GetLoansAsync(householdId, includeClosed, cancellationToken))
            .Select(loan => Map(loan, today)).ToArray();
    }

    public async Task<LoanResponse> GetLoanAsync(
        Guid householdId, Guid loanId, long userId, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, false, cancellationToken);
        return Map(await GetLoanAsync(householdId, loanId, false, cancellationToken), TodayInLisbon());
    }

    public async Task<LoanPaymentResponse> AddLoanPaymentAsync(
        Guid householdId, Guid loanId, long userId, CreateLoanPaymentRequest request, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, true, cancellationToken);
        if (request.Amount <= 0) throw new ValidationException("O valor do pagamento deve ser superior a zero.");
        if (!Enum.IsDefined(request.Type)) throw new ValidationException("O tipo de pagamento não é válido.");
        var loan = await GetLoanAsync(householdId, loanId, true, cancellationToken);
        if (loan.Status != LoanStatus.Active) throw new ConflictException("O empréstimo não está ativo.");
        var payment = LoanCalculator.CreatePayment(loan, request.Date, request.Amount, request.Type, request.Description);
        LoanCalculator.RecordPayment(loan, payment);
        await repository.AddLoanPaymentsAsync([payment], cancellationToken);
        return Map(payment);
    }

    public async Task<LoanPaymentSynchronizationResponse> SynchronizeLoanPaymentsAsync(
        Guid householdId, Guid loanId, long userId, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, true, cancellationToken);
        var loan = await GetLoanAsync(householdId, loanId, true, cancellationToken);
        if (!loan.RecurringExpenseId.HasValue)
            throw new ConflictException("O empréstimo não tem uma despesa recorrente ligada.");
        if (loan.Status == LoanStatus.Cancelled)
            throw new ConflictException("O empréstimo está cancelado.");

        var payments = new List<LoanPayment>();
        if (LoanCalculator.OutstandingPrincipal(loan) > 0)
        {
            var expenses = await repository.GetUnsyncedRecurringExpensesAsync(loan, TodayInLisbon(), cancellationToken);
            foreach (var expense in expenses)
            {
                var payment = LoanCalculator.CreateRecurringPayment(loan, expense);
                LoanCalculator.RecordPayment(loan, payment);
                payments.Add(payment);
                if (loan.Status == LoanStatus.Paid) break;
            }
        }

        if (payments.Count > 0) await repository.AddLoanPaymentsAsync(payments, cancellationToken);
        return new(payments.Count, LoanCalculator.OutstandingPrincipal(loan), loan.Status, payments.Select(Map).ToArray());
    }

    public async Task<LoanPaymentPlanResponse> GetLoanPaymentPlanAsync(
        Guid householdId, Guid loanId, long userId, DateOnly generatedAt, CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(householdId, userId, false, cancellationToken);
        var loan = await GetLoanAsync(householdId, loanId, false, cancellationToken);
        var outstanding = LoanCalculator.OutstandingPrincipal(loan);
        var paidInstallments = loan.Payments.Count(x => x.Type == LoanPaymentType.RegularPayment);
        var remaining = outstanding <= 0 ? 0 : Math.Max(1, loan.TermMonths - paidInstallments);
        var monthlyPayment = LoanCalculator.MonthlyPayment(outstanding, loan.AnnualInterestRate, remaining);
        var items = new List<LoanPaymentPlanItemResponse>(remaining);
        var opening = outstanding;
        for (var number = 1; number <= remaining && opening > 0; number++)
        {
            var interest = LoanCalculator.MonthlyInterest(opening, loan.AnnualInterestRate);
            var principal = number == remaining ? opening : Math.Min(opening, monthlyPayment - interest);
            var payment = LoanCalculator.Money(principal + interest);
            var closing = LoanCalculator.Money(opening - principal);
            items.Add(new(number, loan.StartDate.AddMonths(paidInstallments + number - 1), opening, payment, principal, interest, closing));
            opening = closing;
        }
        return new(loan.Id, generatedAt, outstanding, monthlyPayment, items.Count,
            items.Sum(x => x.Interest), items);
    }

    private async Task ValidateRecurringExpenseAsync(
        Guid householdId, Guid? recurringExpenseId, Guid? exceptLoanId, CancellationToken cancellationToken)
    {
        if (!recurringExpenseId.HasValue) return;
        _ = await repository.GetRecurringExpenseAsync(householdId, recurringExpenseId.Value, cancellationToken)
            ?? throw new ValidationException("A despesa recorrente não pertence ao agregado.");
        if (await repository.IsRecurringExpenseLinkedAsync(recurringExpenseId.Value, exceptLoanId, cancellationToken))
        {
            throw new ConflictException("A despesa recorrente já está ligada a outro empréstimo.");
        }
    }

    private async Task EnsureMemberAsync(Guid householdId, long userId, bool write, CancellationToken cancellationToken)
    {
        var role = await repository.GetMemberRoleAsync(householdId, userId, cancellationToken)
            ?? throw new ForbiddenException("O utilizador não pertence ao agregado indicado.");
        if (write && role == HouseholdRole.Viewer)
            throw new ForbiddenException("O utilizador não tem permissões de escrita neste agregado.");
    }

    private async Task<SavingsAccount> GetAccountAsync(Guid householdId, Guid id, bool tracking, CancellationToken cancellationToken) =>
        await repository.GetSavingsAccountAsync(householdId, id, tracking, cancellationToken)
            ?? throw new NotFoundException("Conta poupança não encontrada.");

    private async Task<Loan> GetLoanAsync(Guid householdId, Guid id, bool tracking, CancellationToken cancellationToken) =>
        await repository.GetLoanAsync(householdId, id, tracking, cancellationToken)
            ?? throw new NotFoundException("Empréstimo não encontrado.");

    private static void ValidateLoanTerms(decimal principal, decimal rate, int months)
    {
        if (principal <= 0) throw new ValidationException("O capital inicial deve ser superior a zero.");
        if (rate < 0 || rate > 100) throw new ValidationException("A taxa de juro anual deve estar entre 0 e 100.");
        if (months <= 0 || months > 1200) throw new ValidationException("O prazo deve estar entre 1 e 1200 meses.");
    }

    private static SavingsAccountResponse Map(SavingsAccount account)
    {
        var transactions = account.Transactions.OrderByDescending(x => x.Date).ThenByDescending(x => x.CreatedAtUtc).Select(Map).ToArray();
        return new(account.Id, account.Name, account.Institution, account.Description, Balance(account),
            account.Transactions.Where(x => x.Type is SavingsTransactionType.InitialDeposit or SavingsTransactionType.Deposit).Sum(x => x.Amount),
            account.Transactions.Where(x => x.Type == SavingsTransactionType.Interest).Sum(x => x.Amount),
            account.Transactions.Where(x => x.Type is SavingsTransactionType.Withdrawal or SavingsTransactionType.Fee).Sum(x => x.Amount),
            account.IsActive, transactions);
    }

    private static SavingsTransactionResponse Map(SavingsTransaction transaction) =>
        new(transaction.Id, transaction.Date, transaction.Amount, SignedAmount(transaction.Type, transaction.Amount), transaction.Type, transaction.Description);

    private static LoanResponse Map(Loan loan, DateOnly asOf)
    {
        var (accruedInterest, outstandingInterest) = LoanCalculator.InterestSummary(loan, asOf);
        return new(
            loan.Id, loan.Name, loan.Lender, loan.OriginalPrincipal, loan.AnnualInterestRate,
            loan.TermMonths, loan.StartDate, LoanCalculator.OutstandingPrincipal(loan),
            loan.Payments.Sum(x => x.PrincipalAmount), loan.Payments.Sum(x => x.InterestAmount),
            loan.Status, loan.RecurringExpenseId,
            loan.Payments.OrderByDescending(x => x.Date).ThenByDescending(x => x.CreatedAtUtc).Select(Map).ToArray())
        {
            TotalAccruedInterest = accruedInterest,
            OutstandingInterest = outstandingInterest
        };
    }

    private static LoanPaymentResponse Map(LoanPayment payment) => new(
        payment.Id, payment.ExpenseId, payment.Date, payment.Amount, payment.PrincipalAmount,
        payment.InterestAmount, payment.Type, payment.Description);

    private static decimal Balance(SavingsAccount account) => account.Transactions.Sum(x => SignedAmount(x.Type, x.Amount));
    private static decimal SignedAmount(SavingsTransactionType type, decimal amount) =>
        type is SavingsTransactionType.Withdrawal or SavingsTransactionType.Fee ? -amount : amount;
    private static string Required(string? value, string message) => string.IsNullOrWhiteSpace(value) ? throw new ValidationException(message) : value.Trim();
    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private DateOnly TodayInLisbon()
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime((timeProvider ?? TimeProvider.System).GetUtcNow(), timeZone).DateTime);
    }
}
