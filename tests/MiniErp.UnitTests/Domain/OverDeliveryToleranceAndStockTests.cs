using FluentAssertions;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.UnitTests.Domain;

public sealed class OverDeliveryToleranceAndStockTests
{
    private static PurchaseOrder CreateApprovedPo(decimal orderedQty)
    {
        var po = new PurchaseOrder(
            "PO-2026-000100",
            Guid.NewGuid(),
            new DateOnly(2026, 12, 17),
            null,
            [new PurchaseOrderItemDraft(Guid.NewGuid(), orderedQty, 1000m, Guid.NewGuid())]);

        po.Submit(Guid.NewGuid());
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        return po;
    }

    [Fact]
    public void OverDeliveryTolerance_ZeroPercent_AllowsExactOrderedQty_AndRejectsExcess()
    {
        var po = CreateApprovedPo(orderedQty: 100m);
        var item = po.Items.Single();

        item.GetMaxReceivableQty(overDeliveryTolerancePercent: 0m).Should().Be(100m);

        // Partial receipt of 60 -> PartiallyReceived, remaining max receivable = 40
        po.RecordReceipt(item.Id, 60m, overDeliveryTolerancePercent: 0m);
        po.Status.Should().Be(PurchaseOrderStatus.PartiallyReceived);
        item.GetMaxReceivableQty(overDeliveryTolerancePercent: 0m).Should().Be(40m);

        // Exceeding 40 by 0.01 must fail
        po.Invoking(p => p.RecordReceipt(item.Id, 40.01m, overDeliveryTolerancePercent: 0m))
            .Should()
            .Throw<DomainConflictException>();

        // Exact 40 completes PO -> Received
        po.RecordReceipt(item.Id, 40m, overDeliveryTolerancePercent: 0m);
        po.Status.Should().Be(PurchaseOrderStatus.Received);
        item.ReceivedQty.Should().Be(100m);
    }

    [Fact]
    public void OverDeliveryTolerance_TenPercent_AllowsUpTo110Percent_AndRejectsAbove()
    {
        var po = CreateApprovedPo(orderedQty: 100m);
        var item = po.Items.Single();

        item.GetMaxReceivableQty(overDeliveryTolerancePercent: 10m).Should().Be(110m);

        // Partial receipt of 60
        po.RecordReceipt(item.Id, 60m, overDeliveryTolerancePercent: 10m);
        po.Status.Should().Be(PurchaseOrderStatus.PartiallyReceived);
        item.GetMaxReceivableQty(overDeliveryTolerancePercent: 10m).Should().Be(50m);

        // 50.01 exceeds 110 total -> rejected
        po.Invoking(p => p.RecordReceipt(item.Id, 50.01m, overDeliveryTolerancePercent: 10m))
            .Should()
            .Throw<DomainConflictException>();

        // 50 reaches 110 total (exact 10% tolerance) -> accepted and marks Received
        po.RecordReceipt(item.Id, 50m, overDeliveryTolerancePercent: 10m);
        po.Status.Should().Be(PurchaseOrderStatus.Received);
        item.ReceivedQty.Should().Be(110m);
        item.RemainingQty.Should().Be(0m);
    }

    [Fact]
    public void StockBalance_IncreaseAndDecrease_EnforcesNonNegativeInvariant()
    {
        var balance = new StockBalance(Guid.NewGuid(), Guid.NewGuid(), 0m);

        balance.Increase(25m);
        balance.Quantity.Should().Be(25m);

        balance.Decrease(10m);
        balance.Quantity.Should().Be(15m);

        balance.Invoking(b => b.Decrease(15.01m))
            .Should()
            .Throw<DomainConflictException>()
            .WithMessage("*Insufficient stock*");

        balance.Quantity.Should().Be(15m);

        balance.Decrease(15m);
        balance.Quantity.Should().Be(0m);

        balance.Invoking(b => b.Increase(0m)).Should().Throw<DomainValidationException>();
        balance.Invoking(b => b.Decrease(-5m)).Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void StockMovement_FactoryMethods_SetSignedQuantitiesAndMovementTypes()
    {
        var matId = Guid.NewGuid();
        var whId = Guid.NewGuid();
        var refId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var grMovement = StockMovement.CreateGoodsReceipt(matId, whId, 12.5m, refId, now, userId);
        grMovement.MovementType.Should().Be(MovementType.GoodsReceipt);
        ((int)grMovement.MovementType).Should().Be(101);
        grMovement.Quantity.Should().Be(12.5m);
        grMovement.ReferenceType.Should().Be("GoodsReceipt");

        var giMovement = StockMovement.CreateGoodsIssue(matId, whId, 4.5m, refId, now, userId);
        giMovement.MovementType.Should().Be(MovementType.GoodsIssue);
        ((int)giMovement.MovementType).Should().Be(261);
        giMovement.Quantity.Should().Be(-4.5m);
        giMovement.ReferenceType.Should().Be("GoodsIssue");
    }
}

