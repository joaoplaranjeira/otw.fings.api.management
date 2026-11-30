using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using otw.fings.api.management.Security;
using otw.fings.api.management.Services.Interfaces;

namespace otw.fings.api.management.Controllers;

[ApiController]
[Authorize]
[Route("api/households/{householdId:guid}/savings-accounts")]
public sealed class SavingsAccountsController(ISavingsLoanService service, ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SavingsAccountResponse>>> GetAll(
        Guid householdId, [FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        Ok(await service.GetSavingsAccountsAsync(householdId, currentUser.UserId, includeInactive, cancellationToken));

    [HttpGet("{accountId:guid}")]
    public async Task<ActionResult<SavingsAccountResponse>> Get(
        Guid householdId, Guid accountId, CancellationToken cancellationToken) =>
        Ok(await service.GetSavingsAccountAsync(householdId, accountId, currentUser.UserId, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<SavingsAccountResponse>> Create(
        Guid householdId, CreateSavingsAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await service.CreateSavingsAccountAsync(householdId, currentUser.UserId, request, cancellationToken);
        return Created($"/api/households/{householdId}/savings-accounts/{account.Id}", account);
    }

    [HttpPatch("{accountId:guid}")]
    public async Task<ActionResult<SavingsAccountResponse>> Update(
        Guid householdId, Guid accountId, UpdateSavingsAccountRequest request, CancellationToken cancellationToken) =>
        Ok(await service.UpdateSavingsAccountAsync(householdId, accountId, currentUser.UserId, request, cancellationToken));

    [HttpPost("{accountId:guid}/transactions")]
    public async Task<ActionResult<SavingsTransactionResponse>> AddTransaction(
        Guid householdId, Guid accountId, CreateSavingsTransactionRequest request, CancellationToken cancellationToken)
    {
        var transaction = await service.AddSavingsTransactionAsync(
            householdId, accountId, currentUser.UserId, request, cancellationToken);
        return Created($"/api/households/{householdId}/savings-accounts/{accountId}/transactions/{transaction.Id}", transaction);
    }
}
