using FluentAssertions;
using MiniErp.Application.Features.GoodsReceipts;
using MiniErp.Application.Features.Stock;

namespace MiniErp.UnitTests.Validators;

public sealed class GoodsReceiptAndStockValidatorTests
{
    [Fact]
    public void PostGoodsReceiptValidator_RejectsEmptyItemsDuplicatePoItemsAndNonPositiveQty()
    {
        var validator = new PostGoodsReceiptRequestValidator();
        var poId = Guid.NewGuid();
        var poItemId = Guid.NewGuid();

        validator.Validate(new PostGoodsReceiptRequest(poId, null, null, [])).IsValid.Should().BeFalse();

        validator.Validate(new PostGoodsReceiptRequest(
            poId,
            null,
            null,
            [
                new PostGoodsReceiptItemRequest(poItemId, 5m),
                new PostGoodsReceiptItemRequest(poItemId, 3m)
            ])).IsValid.Should().BeFalse();

        validator.Validate(new PostGoodsReceiptRequest(
            poId,
            null,
            null,
            [new PostGoodsReceiptItemRequest(poItemId, 0m)])).IsValid.Should().BeFalse();

        validator.Validate(new PostGoodsReceiptRequest(
            poId,
            new DateOnly(2026, 12, 17),
            "DN-001",
            [new PostGoodsReceiptItemRequest(poItemId, 5m)])).IsValid.Should().BeTrue();
    }

    [Fact]
    public void GoodsIssueValidator_RejectsEmptyIdsOrNonPositiveQuantity()
    {
        var validator = new GoodsIssueRequestValidator();

        validator.Validate(new GoodsIssueRequest(Guid.Empty, Guid.NewGuid(), 5m, null)).IsValid.Should().BeFalse();
        validator.Validate(new GoodsIssueRequest(Guid.NewGuid(), Guid.Empty, 5m, null)).IsValid.Should().BeFalse();
        validator.Validate(new GoodsIssueRequest(Guid.NewGuid(), Guid.NewGuid(), 0m, null)).IsValid.Should().BeFalse();
        validator.Validate(new GoodsIssueRequest(Guid.NewGuid(), Guid.NewGuid(), -2m, null)).IsValid.Should().BeFalse();
        validator.Validate(new GoodsIssueRequest(Guid.NewGuid(), Guid.NewGuid(), 5m, "Production issue")).IsValid.Should().BeTrue();
    }
}

