using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Common.Security;
using MiniErp.Application.Features.PurchaseOrders;

namespace MiniErp.Api.Controllers;

[ApiController]
[Route("api/v1/purchase-orders")]
[Authorize]
public sealed class PurchaseOrdersController : ControllerBase
{
    private readonly IPurchaseOrderService _purchaseOrderService;

    public PurchaseOrdersController(IPurchaseOrderService purchaseOrderService)
    {
        _purchaseOrderService = purchaseOrderService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<PurchaseOrderSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<PurchaseOrderSummaryDto>>> GetAll(
        [FromQuery] PurchaseOrderQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _purchaseOrderService.GetPagedAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var purchaseOrder = await _purchaseOrderService.GetByIdAsync(id, cancellationToken);
        return Ok(purchaseOrder);
    }

    [HttpPost]
    [Authorize(Policy = Policies.PurchaserOnly)]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> Create(
        [FromBody] CreatePurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _purchaseOrderService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.PurchaserOnly)]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> Update(
        Guid id,
        [FromBody] UpdatePurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _purchaseOrderService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/submit")]
    [Authorize(Policy = Policies.PurchaserOnly)]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> Submit(
        Guid id,
        CancellationToken cancellationToken)
    {
        var submitted = await _purchaseOrderService.SubmitAsync(id, cancellationToken);
        return Ok(submitted);
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = Policies.ApproverOnly)]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> Approve(
        Guid id,
        CancellationToken cancellationToken)
    {
        var approved = await _purchaseOrderService.ApproveAsync(id, cancellationToken);
        return Ok(approved);
    }

    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Policies.ApproverOnly)]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> Reject(
        Guid id,
        [FromBody] RejectPurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        var rejected = await _purchaseOrderService.RejectAsync(id, request, cancellationToken);
        return Ok(rejected);
    }

    [HttpPost("{id:guid}/reopen")]
    [Authorize(Policy = Policies.PurchaserOnly)]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> Reopen(
        Guid id,
        CancellationToken cancellationToken)
    {
        var reopened = await _purchaseOrderService.ReopenAsync(id, cancellationToken);
        return Ok(reopened);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Policies.PurchaserOnly)]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseOrderDetailDto>> Cancel(
        Guid id,
        CancellationToken cancellationToken)
    {
        var cancelled = await _purchaseOrderService.CancelAsync(id, cancellationToken);
        return Ok(cancelled);
    }
}

