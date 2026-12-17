using FluentAssertions;
using MiniErp.Application.Features.PurchaseOrders;

namespace MiniErp.UnitTests.Validators;

public sealed class PurchaseOrderValidatorTests
{
    [Fact]
    public void CreatePurchaseOrderValidator_AllowsEmptyItemsDraft_AndRejectsInvalidItemQuantities()
    {
        var validator = new CreatePurchaseOrderRequestValidator();

        var emptyDraft = new CreatePurchaseOrderRequest(
            Guid.NewGuid(),
            new DateOnly(2026, 12, 17),
            "Draft without items",
            []);
        validator.Validate(emptyDraft).IsValid.Should().BeTrue();

        var invalidQty = new CreatePurchaseOrderRequest(
            Guid.NewGuid(),
            new DateOnly(2026, 12, 17),
            null,
            [new PurchaseOrderItemRequest(Guid.NewGuid(), 0m, 100m, Guid.NewGuid())]);
        validator.Validate(invalidQty).IsValid.Should().BeFalse();

        var negativePrice = new CreatePurchaseOrderRequest(
            Guid.NewGuid(),
            new DateOnly(2026, 12, 17),
            null,
            [new PurchaseOrderItemRequest(Guid.NewGuid(), 5m, -1m, Guid.NewGuid())]);
        validator.Validate(negativePrice).IsValid.Should().BeFalse();
    }

    [Fact]
    public void RejectPurchaseOrderValidator_RejectsEmptyOrTooLongReason()
    {
        var validator = new RejectPurchaseOrderRequestValidator();

        validator.Validate(new RejectPurchaseOrderRequest("")).IsValid.Should().BeFalse();
        validator.Validate(new RejectPurchaseOrderRequest("   ")).IsValid.Should().BeFalse();
        validator.Validate(new RejectPurchaseOrderRequest(new string('R', 501))).IsValid.Should().BeFalse();
        validator.Validate(new RejectPurchaseOrderRequest("Budget exceeded")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void PurchaseOrderQueryValidator_RejectsInvalidDateRangeOrPaging()
    {
        var validator = new PurchaseOrderQueryValidator();

        validator.Validate(new PurchaseOrderQuery
        {
            Page = 1,
            PageSize = 20,
            FromDate = new DateOnly(2026, 12, 20),
            ToDate = new DateOnly(2026, 12, 10)
        }).IsValid.Should().BeFalse();

        validator.Validate(new PurchaseOrderQuery { Page = 0, PageSize = 20 }).IsValid.Should().BeFalse();
        validator.Validate(new PurchaseOrderQuery { Page = 1, PageSize = 101 }).IsValid.Should().BeFalse();

        validator.Validate(new PurchaseOrderQuery
        {
            Page = 1,
            PageSize = 20,
            FromDate = new DateOnly(2026, 12, 1),
            ToDate = new DateOnly(2026, 12, 31)
        }).IsValid.Should().BeTrue();
    }
}

