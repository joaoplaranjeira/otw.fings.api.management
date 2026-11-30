namespace otw.fings.api.management.Services;

internal static class LoanCalculator
{
    public static decimal OutstandingPrincipal(Loan loan) =>
        Math.Max(0, loan.OriginalPrincipal - loan.Payments.Sum(x => x.PrincipalAmount));

    public static LoanPayment CreatePayment(
        Loan loan,
        DateOnly date,
        decimal requestedAmount,
        LoanPaymentType type,
        string? description,
        Guid? expenseId = null,
        bool capAtMaximum = false)
    {
        var outstanding = OutstandingPrincipal(loan);
        if (outstanding <= 0) throw new ConflictException("O empréstimo já se encontra liquidado.");

        var interest = type == LoanPaymentType.RegularPayment
            ? MonthlyInterest(outstanding, loan.AnnualInterestRate)
            : 0m;
        var maximum = outstanding + interest;
        if (!capAtMaximum && requestedAmount > maximum)
        {
            throw new ValidationException("O pagamento não pode ultrapassar o valor necessário para liquidar o empréstimo.");
        }
        var amount = Math.Min(requestedAmount, maximum);
        var interestPaid = Math.Min(amount, interest);
        var principalPaid = Math.Min(outstanding, amount - interestPaid);
        if (principalPaid <= 0 && !expenseId.HasValue && type != LoanPaymentType.Adjustment)
        {
            throw new ValidationException("O pagamento não é suficiente para amortizar capital.");
        }

        return new LoanPayment
        {
            LoanId = loan.Id,
            ExpenseId = expenseId,
            Date = date,
            Amount = Money(amount),
            PrincipalAmount = Money(principalPaid),
            InterestAmount = Money(interestPaid),
            Type = type,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };
    }

    public static LoanPayment CreateRecurringPayment(Loan loan, Expense expense)
    {
        var description = $"Pagamento automático — {expense.Description}";
        return CreatePayment(loan, expense.Date, expense.Amount, LoanPaymentType.RegularPayment,
            description[..Math.Min(description.Length, 500)], expense.Id, capAtMaximum: true);
    }

    public static void RecordPayment(Loan loan, LoanPayment payment)
    {
        payment.Loan = loan;
        loan.Payments.Add(payment);
        loan.PaymentRevision++;
        if (OutstandingPrincipal(loan) == 0) loan.Status = LoanStatus.Paid;
    }

    public static (decimal Accrued, decimal Outstanding) InterestSummary(Loan loan, DateOnly asOf)
    {
        var payments = loan.Payments.Where(x => x.Date <= asOf).OrderBy(x => x.Date).ToArray();
        var paidInterest = payments.Sum(x => x.InterestAmount);
        var principal = loan.OriginalPrincipal;
        var scheduledInterest = 0m;
        var paymentIndex = 0;
        var monthsElapsed = (asOf.Year - loan.StartDate.Year) * 12 + asOf.Month - loan.StartDate.Month;
        var lastMonth = Math.Min(monthsElapsed, loan.TermMonths - 1);

        for (var month = 0; month <= lastMonth; month++)
        {
            var dueDate = loan.StartDate.AddMonths(month);
            if (dueDate > asOf) break;

            while (paymentIndex < payments.Length && payments[paymentIndex].Date < dueDate)
            {
                principal -= payments[paymentIndex].PrincipalAmount;
                paymentIndex++;
            }
            if (principal <= 0) break;

            scheduledInterest += MonthlyInterest(principal, loan.AnnualInterestRate);
        }

        var outstanding = Math.Max(0, scheduledInterest - paidInterest);
        return (paidInterest + outstanding, outstanding);
    }

    public static decimal MonthlyInterest(decimal principal, decimal annualRate) =>
        Money(principal * annualRate / 1200m);

    public static decimal MonthlyPayment(decimal principal, decimal annualRate, int months)
    {
        if (months <= 0 || principal <= 0) return 0;
        var rate = annualRate / 1200m;
        if (rate == 0) return Money(principal / months);
        var factor = (decimal)Math.Pow(1 + (double)rate, months);
        return Money(principal * rate * factor / (factor - 1));
    }

    public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
