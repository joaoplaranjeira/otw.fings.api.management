using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using otw.fings.api.management.Security;
using otw.fings.api.management.Services.Interfaces;

namespace otw.fings.api.management.Controllers;

[ApiController]
[Authorize]
[Route("api/households/{householdId:guid}/loans")]
public sealed class LoansController(ISavingsLoanService service, ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LoanResponse>>> GetAll(
        Guid householdId, [FromQuery] bool includeClosed, CancellationToken cancellationToken) =>
        Ok(await service.GetLoansAsync(householdId, currentUser.UserId, includeClosed, cancellationToken));

    [HttpGet("{loanId:guid}")]
    public async Task<ActionResult<LoanResponse>> Get(
        Guid householdId, Guid loanId, CancellationToken cancellationToken) =>
        Ok(await service.GetLoanAsync(householdId, loanId, currentUser.UserId, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<LoanResponse>> Create(
        Guid householdId, CreateLoanRequest request, CancellationToken cancellationToken)
    {
        var loan = await service.CreateLoanAsync(householdId, currentUser.UserId, request, cancellationToken);
        return Created($"/api/households/{householdId}/loans/{loan.Id}", loan);
    }

    [HttpPatch("{loanId:guid}")]
    public async Task<ActionResult<LoanResponse>> Update(
        Guid householdId, Guid loanId, UpdateLoanRequest request, CancellationToken cancellationToken) =>
        Ok(await service.UpdateLoanAsync(householdId, loanId, currentUser.UserId, request, cancellationToken));

    [HttpPost("{loanId:guid}/payments")]
    public async Task<ActionResult<LoanPaymentResponse>> AddPayment(
        Guid householdId, Guid loanId, CreateLoanPaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = await service.AddLoanPaymentAsync(householdId, loanId, currentUser.UserId, request, cancellationToken);
        return Created($"/api/households/{householdId}/loans/{loanId}/payments/{payment.Id}", payment);
    }

    [HttpPost("{loanId:guid}/payments/sync")]
    public async Task<ActionResult<LoanPaymentSynchronizationResponse>> SynchronizePayments(
        Guid householdId, Guid loanId, CancellationToken cancellationToken) =>
        Ok(await service.SynchronizeLoanPaymentsAsync(householdId, loanId, currentUser.UserId, cancellationToken));

    [HttpGet("{loanId:guid}/payment-plan")]
    public async Task<ActionResult<LoanPaymentPlanResponse>> GetPaymentPlan(
        Guid householdId, Guid loanId, CancellationToken cancellationToken) =>
        Ok(await service.GetLoanPaymentPlanAsync(
            householdId, loanId, currentUser.UserId, TodayInLisbon(), cancellationToken));

    private static DateOnly TodayInLisbon()
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timeZone).DateTime);
    }
}
