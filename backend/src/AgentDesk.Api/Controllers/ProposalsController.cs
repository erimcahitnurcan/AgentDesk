using AgentDesk.Api.Contracts;
using AgentDesk.Api.Domain;
using AgentDesk.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgentDesk.Api.Controllers;

/// <summary>
/// The approval side of AI proposals. Only these endpoints apply a proposal, and only on an
/// explicit user decision.
/// </summary>
[ApiController]
[Route("api/proposals")]
public sealed class ProposalsController(ProposalService proposals) : ControllerBase
{
    /// <summary>Proposals in one state (default: Pending), newest first.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProposalResponse>>> List(
        [FromQuery] ProposalState state = ProposalState.Pending, CancellationToken ct = default) =>
        Ok(await proposals.ListAsync(state, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProposalResponse>> Get(int id, CancellationToken ct) =>
        await proposals.GetAsync(id, ct) is { } proposal ? Ok(proposal) : NotFound();

    [HttpPost("{id:int}/approve")]
    [Consumes("application/json")]
    public async Task<ActionResult<ProposalResponse>> Approve(int id, ProposalDecisionRequest _, CancellationToken ct) =>
        ToActionResult(await proposals.ApproveAsync(id, ct));

    [HttpPost("{id:int}/reject")]
    [Consumes("application/json")]
    public async Task<ActionResult<ProposalResponse>> Reject(int id, ProposalDecisionRequest _, CancellationToken ct) =>
        ToActionResult(await proposals.RejectAsync(id, ct));

    private ActionResult<ProposalResponse> ToActionResult(DecisionResult result) => result.Outcome switch
    {
        DecisionOutcome.Ok => Ok(result.Proposal),
        DecisionOutcome.NotFound => NotFound(),
        DecisionOutcome.NotPending => Problem(
            title: "This proposal was already decided",
            detail: $"It is {result.Proposal!.State}.",
            statusCode: StatusCodes.Status409Conflict),
        _ => Problem(
            title: "The work item changed after this proposal was made, so it was not applied",
            detail: "It was not applied. Ask the assistant again if you still want the change.",
            statusCode: StatusCodes.Status409Conflict),
    };
}
