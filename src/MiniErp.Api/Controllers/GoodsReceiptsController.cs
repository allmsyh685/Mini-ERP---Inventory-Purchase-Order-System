using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Common.Security;
using MiniErp.Application.Features.GoodsReceipts;

namespace MiniErp.Api.Controllers;

[ApiController]
[Route("api/v1/goods-receipts")]
[Authorize]
public sealed class GoodsReceiptsController : ControllerBase
{
    private readonly IGoodsReceiptService _goodsReceiptService;

    public GoodsReceiptsController(IGoodsReceiptService goodsReceiptService)
    {
        _goodsReceiptService = goodsReceiptService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<GoodsReceiptSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<GoodsReceiptSummaryDto>>> GetAll(
        [FromQuery] GoodsReceiptQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _goodsReceiptService.GetPagedAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GoodsReceiptDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GoodsReceiptDetailDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var gr = await _goodsReceiptService.GetByIdAsync(id, cancellationToken);
        return Ok(gr);
    }

    [HttpPost]
    [Authorize(Policy = Policies.WarehouseOnly)]
    [ProducesResponseType(typeof(GoodsReceiptDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GoodsReceiptDetailDto>> Post(
        [FromBody] PostGoodsReceiptRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _goodsReceiptService.PostAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
}

