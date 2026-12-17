using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Application.Features.AuditLogs;
using MiniErp.Application.Features.Auth;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.PurchaseOrders;
using MiniErp.Application.Features.Reports;
using MiniErp.Application.Features.Stock;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;

namespace MiniErp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IVendorService, VendorService>();
        services.AddScoped<IMaterialService, MaterialService>();
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
        services.AddScoped<IGoodsReceiptService, GoodsReceiptService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IAuditLogService, AuditLogService>();

        return services;
    }
}
