using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using otw.fings.api.management.Domain.Entities;
using otw.fings.api.management.Domain.Enums;
using otw.fings.api.management.DTOs;
using otw.fings.api.management.Infrastructure.Data;
using otw.fings.api.management.Infrastructure.Repositories;
using otw.fings.api.management.Services;

namespace otw.fings.api.management.Tests;

public sealed class SavingsLoanServiceTests
{
    [Fact]
    public async Task SavingsAccount_TracksDepositsInterestAndWithdrawals()
    {
        await using var db = CreateDbContext();
        var household = await SeedAsync(db);
        var service = new SavingsLoanService(new SavingsLoanRepository(db));
        var account = await service.CreateSavingsAccountAsync(
            household.Id, 1, new("Fundo de emergência", "Banco", null, 1000m, new DateOnly(2026, 1, 1)), default);

        await service.AddSavingsTransactionAsync(
            household.Id, account.Id, 1, new(new DateOnly(2026, 2, 1), 200m, SavingsTransactionType.Deposit, "Reforço"), default);
        await service.AddSavingsTransactionAsync(
            household.Id, account.Id, 1, new(new DateOnly(2026, 2, 28), 5m, SavingsTransactionType.Interest, "Juros"), default);
        await service.AddSavingsTransactionAsync(
            household.Id, account.Id, 1, new(new DateOnly(2026, 3, 1), 100m, SavingsTransactionType.Withdrawal, "Levantamento"), default);

        var result = await service.GetSavingsAccountAsync(household.Id, account.Id, 1, default);
        Assert.Equal(1105m, result.Balance);
        Assert.Equal(1200m, result.TotalDeposits);
        Assert.Equal(5m, result.TotalInterest);
        Assert.Equal(100m, result.TotalWithdrawals);
    }

    [Fact]
    public async Task SavingsAccount_RejectsWithdrawalAboveBalance()
    {
        await using var db = CreateDbContext();
        var household = await SeedAsync(db);
        var service = new SavingsLoanService(new SavingsLoanRepository(db));
        var account = await service.CreateSavingsAccountAsync(
            household.Id, 1, new("Poupança", null, null, 50m, new DateOnly(2026, 1, 1)), default);

        await Assert.ThrowsAsync<ValidationException>(() => service.AddSavingsTransactionAsync(
            household.Id, account.Id, 1,
            new(new DateOnly(2026, 2, 1), 51m, SavingsTransactionType.Withdrawal, null), default));
    }

    [Fact]
    public async Task Loan_AllocatesInterestAndRecalculatesPaymentPlanAfterAmortization()
    {
        await using var db = CreateDbContext();
        var household = await SeedAsync(db);
        var service = new SavingsLoanService(new SavingsLoanRepository(db));
        var loan = await service.CreateLoanAsync(
            household.Id, 1, new("Crédito", "Banco", 1200m, 12m, 12, new DateOnly(2026, 1, 1)), default);

        var regular = await service.AddLoanPaymentAsync(
            household.Id, loan.Id, 1,
            new(new DateOnly(2026, 1, 1), 110m, LoanPaymentType.RegularPayment), default);
        var extra = await service.AddLoanPaymentAsync(
            household.Id, loan.Id, 1,
            new(new DateOnly(2026, 1, 15), 100m, LoanPaymentType.ExtraAmortization), default);
        var plan = await service.GetLoanPaymentPlanAsync(
            household.Id, loan.Id, 1, new DateOnly(2026, 1, 15), default);

        Assert.Equal(12m, regular.InterestAmount);
        Assert.Equal(98m, regular.PrincipalAmount);
        Assert.Equal(100m, extra.PrincipalAmount);
        Assert.Equal(1002m, plan.OutstandingPrincipal);
        Assert.Equal(11, plan.RemainingPayments);
        Assert.Equal(0m, plan.Items[^1].ClosingPrincipal);
    }

    [Fact]
    public async Task RecurringExpenseMaterialization_CreatesLinkedLoanPaymentOnce()
    {
        await using var db = CreateDbContext();
        var household = await SeedAsync(db);
        var category = new Category { HouseholdId = household.Id, Name = "Créditos" };
        db.Categories.Add(category);
        var recurring = new RecurringExpense
        {
            HouseholdId = household.Id,
            CreatedByUserId = 1,
            CategoryId = category.Id,
            Description = "Prestação",
            Amount = 110m,
            Frequency = RecurrenceFrequency.Monthly,
            StartDate = new DateOnly(2026, 1, 1),
            NextOccurrenceDate = new DateOnly(2026, 1, 1)
        };
        var loan = new Loan
        {
            HouseholdId = household.Id,
            Name = "Crédito",
            OriginalPrincipal = 1200m,
            AnnualInterestRate = 12m,
            TermMonths = 12,
            StartDate = new DateOnly(2026, 1, 1),
            RecurringExpenseId = recurring.Id
        };
        db.AddRange(recurring, loan);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var financeRepository = new FinanceRepository(db);
        var trackedRecurring = await financeRepository.GetRecurringExpenseAsync(household.Id, recurring.Id, default);
        var materializer = new RecurringExpenseMaterializer(financeRepository);
        var created = await materializer.MaterializeAsync(trackedRecurring!, new DateOnly(2026, 1, 1), default);

        Assert.Equal(1, created);
        var payment = await db.LoanPayments.SingleAsync();
        var expense = await db.Expenses.SingleAsync();
        Assert.Equal(expense.Id, payment.ExpenseId);
        Assert.Equal(98m, payment.PrincipalAmount);
        Assert.Equal(12m, payment.InterestAmount);
    }

    [Fact]
    public async Task SynchronizePayments_ImportsOnlyConfirmedPastExpensesFromLoanStartAndCanBeRepeated()
    {
        await using var db = CreateDbContext();
        var household = await SeedAsync(db);
        var start = new DateOnly(2026, 1, 1);
        var today = new DateOnly(2026, 5, 1);
        var recurring = new RecurringExpense { HouseholdId = household.Id };
        db.RecurringExpenses.Add(recurring);
        await db.SaveChangesAsync();
        var service = new SavingsLoanService(new SavingsLoanRepository(db), new FixedTimeProvider());
        var loan = await service.CreateLoanAsync(household.Id, 1,
            new("Crédito", null, 1200m, 12m, 12, start, recurring.Id), default);

        Expense Occurrence(DateOnly date, FinancialRecordStatus status = FinancialRecordStatus.Confirmed) => new()
        {
            HouseholdId = household.Id, RecurringExpenseId = recurring.Id,
            Origin = ExpenseOrigin.Recurring, Date = date, Amount = 110m, Status = status
        };
        var first = Occurrence(start);
        var second = Occurrence(start.AddMonths(1));
        var alreadyLinked = Occurrence(start.AddMonths(2));
        db.Expenses.AddRange(Occurrence(start.AddDays(-1)), second, first, alreadyLinked,
            Occurrence(start.AddMonths(3), FinancialRecordStatus.Cancelled), Occurrence(today),
            Occurrence(today.AddDays(1)));
        var existing = new LoanPayment
        {
            LoanId = loan.Id, ExpenseId = alreadyLinked.Id, Date = alreadyLinked.Date,
            Amount = 110m, PrincipalAmount = 98m, InterestAmount = 12m, Type = LoanPaymentType.RegularPayment
        };
        db.LoanPayments.Add(existing);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await service.SynchronizeLoanPaymentsAsync(household.Id, loan.Id, 1, default);
        Assert.Equal(2, result.CreatedCount);
        Assert.Equal(new Guid?[] { first.Id, second.Id }, result.Payments.Select(x => x.ExpenseId));
        Assert.Equal(11.02m, result.Payments[0].InterestAmount);
        Assert.Equal(99.97m, result.Payments[1].PrincipalAmount);
        db.ChangeTracker.Clear();

        var retry = await service.SynchronizeLoanPaymentsAsync(household.Id, loan.Id, 1, default);
        Assert.Equal(0, retry.CreatedCount);
        Assert.Equal(result.OutstandingPrincipal, retry.OutstandingPrincipal);
        Assert.Equal(3, await db.LoanPayments.CountAsync());
        Assert.Equal(98m, (await db.LoanPayments.FindAsync(existing.Id))!.PrincipalAmount);
        Assert.Equal(7, await db.Expenses.CountAsync());
    }

    [Fact]
    public async Task GetLoan_SeparatesPrincipalPaidFromInterestPaidAndAccrued()
    {
        await using var db = CreateDbContext();
        var household = await SeedAsync(db);
        var service = new SavingsLoanService(new SavingsLoanRepository(db), new FixedTimeProvider());
        var loan = await service.CreateLoanAsync(household.Id, 1,
            new("Crédito", null, 1200m, 12m, 3, new DateOnly(2026, 3, 1)), default);
        await service.AddLoanPaymentAsync(household.Id, loan.Id, 1,
            new(new DateOnly(2026, 3, 1), 110m), default);
        await service.AddLoanPaymentAsync(household.Id, loan.Id, 1,
            new(new DateOnly(2026, 4, 15), 102m, LoanPaymentType.ExtraAmortization), default);
        db.ChangeTracker.Clear();

        var result = await service.GetLoanAsync(household.Id, loan.Id, 1, default);

        Assert.Equal(200m, result.TotalPrincipalPaid);
        Assert.Equal(1000m, result.OutstandingPrincipal);
        Assert.Equal(12m, result.TotalInterestPaid);
        Assert.Equal(33.02m, result.TotalAccruedInterest);
        Assert.Equal(21.02m, result.OutstandingInterest);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private static FingsDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<FingsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(x => x.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new FingsDbContext(options);
    }

    private static async Task<Household> SeedAsync(FingsDbContext db)
    {
        var user = new User
        {
            Id = 1,
            Name = "Owner",
            Username = "owner",
            Email = "owner@example.com",
            InsertedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };
        var household = new Household { Name = "Família" };
        db.AddRange(user, household, new HouseholdMember
        {
            HouseholdId = household.Id,
            UserId = user.Id,
            Role = HouseholdRole.Owner
        });
        await db.SaveChangesAsync();
        return household;
    }
}
