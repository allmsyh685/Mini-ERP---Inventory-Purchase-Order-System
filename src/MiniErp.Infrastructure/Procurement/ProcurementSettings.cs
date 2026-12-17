using Microsoft.Extensions.Configuration;
using MiniErp.Application.Common.Interfaces;

namespace MiniErp.Infrastructure.Procurement;

public sealed class ProcurementSettings : IProcurementSettings
{
    public ProcurementSettings(IConfiguration configuration)
    {
        var configured = configuration.GetValue<decimal?>("Procurement:OverDeliveryTolerancePercent") ?? 0m;
        OverDeliveryTolerancePercent = configured < 0m ? 0m : configured;
    }

    public decimal OverDeliveryTolerancePercent { get; }
}

