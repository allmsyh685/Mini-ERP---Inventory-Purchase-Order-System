using FluentAssertions;
using MiniErp.Application.Features.AuditLogs;
using MiniErp.Application.Features.Reports;
using MiniErp.Application.Features.Stock;

namespace MiniErp.UnitTests.Validators;

public sealed class ReportingAndAuditQueryValidatorTests
{
    [Fact]
    public void StockBalanceQueryValidator_ValidatesPagingAndSearchLength()
    {
        var validator = new StockBalanceQueryValidator();

        validator.Validate(new StockBalanceQuery { Page = 0, PageSize = 20 }).IsValid.Should().BeFalse();
        validator.Validate(new StockBalanceQuery { Page = 1, PageSize = 101 }).IsValid.Should().BeFalse();
        validator.Validate(new StockBalanceQuery { Page = 1, PageSize = 20, Search = new string('S', 101) }).IsValid.Should().BeFalse();
        validator.Validate(new StockBalanceQuery { Page = 1, PageSize = 20, Search = "STEEL" }).IsValid.Should().BeTrue();
    }

    [Fact]
    public void StockMovementQueryValidator_ValidatesDateRangeAndPaging()
    {
        var validator = new StockMovementQueryValidator();
        var now = DateTimeOffset.UtcNow;

        validator.Validate(new StockMovementQuery
        {
            Page = 1,
            PageSize = 20,
            FromDate = now,
            ToDate = now.AddMinutes(-1)
        }).IsValid.Should().BeFalse();

        validator.Validate(new StockMovementQuery
        {
            Page = 1,
            PageSize = 20,
            FromDate = now.AddDays(-7),
            ToDate = now
        }).IsValid.Should().BeTrue();
    }

    [Fact]
    public void OpenPurchaseOrdersQueryValidator_ValidatesDateRangeAndPaging()
    {
        var validator = new OpenPurchaseOrdersQueryValidator();

        validator.Validate(new OpenPurchaseOrdersQuery
        {
            Page = 1,
            PageSize = 20,
            FromDate = new DateOnly(2026, 12, 20),
            ToDate = new DateOnly(2026, 12, 10)
        }).IsValid.Should().BeFalse();

        validator.Validate(new OpenPurchaseOrdersQuery
        {
            Page = 1,
            PageSize = 20,
            FromDate = new DateOnly(2026, 12, 1),
            ToDate = new DateOnly(2026, 12, 31)
        }).IsValid.Should().BeTrue();
    }

    [Fact]
    public void AuditLogQueryValidator_ValidatesDateRangeEntityLengthAndPaging()
    {
        var validator = new AuditLogQueryValidator();
        var now = DateTimeOffset.UtcNow;

        validator.Validate(new AuditLogQuery { Page = 0 }).IsValid.Should().BeFalse();
        validator.Validate(new AuditLogQuery { EntityName = new string('E', 101) }).IsValid.Should().BeFalse();
        validator.Validate(new AuditLogQuery { FromDate = now, ToDate = now.AddSeconds(-1) }).IsValid.Should().BeFalse();
        validator.Validate(new AuditLogQuery
        {
            Page = 1,
            PageSize = 50,
            EntityName = "PurchaseOrder",
            Action = "Updated",
            FromDate = now.AddDays(-1),
            ToDate = now
        }).IsValid.Should().BeTrue();
    }
}

