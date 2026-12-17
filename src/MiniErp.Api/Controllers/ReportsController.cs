using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.Reports;

namespace MiniErp.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet("open-purchase-orders")]
    [ProducesResponseType(typeof(PagedResponse<OpenPurchaseOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<OpenPurchaseOrderDto>>> GetOpenPurchaseOrders(
        [FromQuery] OpenPurchaseOrdersQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _reportService.GetOpenPurchaseOrdersAsync(query, cancellationToken);
        return Ok(result);
    }
}

