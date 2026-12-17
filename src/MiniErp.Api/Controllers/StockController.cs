using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Common.Security;
using MiniErp.Application.Features.Stock;

namespace MiniErp.Api.Controllers;

[ApiController]
[Route("api/v1/stock")]
[Authorize]
public sealed class StockController : ControllerBase
{
    private readonly IStockService _stockService;

    public StockController(IStockService stockService)
    {
        _stockService = stockService;
    }

    [HttpGet("balances")]
    [ProducesResponseType(typeof(PagedResponse<StockBalanceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<StockBalanceDto>>> GetBalances(
        [FromQuery] StockBalanceQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _stockService.GetBalancesAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("movements")]
    [ProducesResponseType(typeof(PagedResponse<StockMovementDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<StockMovementDto>>> GetMovements(
        [FromQuery] StockMovementQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _stockService.GetMovementsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpPost("goods-issue")]
    [Authorize(Policy = Policies.WarehouseOnly)]
    [ProducesResponseType(typeof(GoodsIssueResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GoodsIssueResponse>> PostGoodsIssue(
        [FromBody] GoodsIssueRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _stockService.PostGoodsIssueAsync(request, cancellationToken);
        return Ok(result);
    }
}
