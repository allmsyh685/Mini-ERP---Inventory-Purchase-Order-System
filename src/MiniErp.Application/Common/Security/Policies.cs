namespace MiniErp.Application.Common.Security;

public static class Policies
{
    public const string AdminOnly = nameof(AdminOnly);
    public const string PurchaserOnly = nameof(PurchaserOnly);
    public const string ApproverOnly = nameof(ApproverOnly);
    public const string WarehouseOnly = nameof(WarehouseOnly);
}

