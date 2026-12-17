using FluentAssertions;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.UnitTests.Domain;

public sealed class PurchaseOrderStateMachineTests
{
    private static PurchaseOrder CreateDraftWithOneItem(decimal orderedQty = 10m, decimal unitPrice = 5000m)
    {
        return new PurchaseOrder(
            "PO-2026-000001",
            Guid.NewGuid(),
            new DateOnly(2026, 12, 17),
            "Initial draft",
            [new PurchaseOrderItemDraft(Guid.NewGuid(), orderedQty, unitPrice, Guid.NewGuid())]);
    }

    [Fact]
    public void HappyPath_AllValidTransitions_DraftToReceived_Succeed()
    {
        var submitterId = Guid.NewGuid();
        var approverId = Guid.NewGuid();
        var approvedAt = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        var po = CreateDraftWithOneItem(orderedQty: 10m);
        po.Status.Should().Be(PurchaseOrderStatus.Draft);

        po.UpdateDraft(
            po.VendorId,
            new DateOnly(2026, 12, 18),
            "Updated draft",
            [new PurchaseOrderItemDraft(Guid.NewGuid(), 10m, 4500m, Guid.NewGuid())]);
        po.Notes.Should().Be("Updated draft");

        po.Submit(submitterId);
        po.Status.Should().Be(PurchaseOrderStatus.Submitted);
        po.SubmittedBy.Should().Be(submitterId);

        po.Approve(approverId, approvedAt);
        po.Status.Should().Be(PurchaseOrderStatus.Approved);
        po.ApprovedBy.Should().Be(approverId);
        po.ApprovedAt.Should().Be(approvedAt);

        var itemId = po.Items.Single().Id;
        po.RecordReceipt(itemId, 4m);
        po.Status.Should().Be(PurchaseOrderStatus.PartiallyReceived);
        po.Items.Single().ReceivedQty.Should().Be(4m);
        po.Items.Single().RemainingQty.Should().Be(6m);

        po.RecordReceipt(itemId, 6m);
        po.Status.Should().Be(PurchaseOrderStatus.Received);
        po.Items.Single().ReceivedQty.Should().Be(10m);
        po.Items.Single().RemainingQty.Should().Be(0m);
    }

    [Fact]
    public void RejectAndReopen_ValidTransitions_ReturnToDraftAndAllowResubmit()
    {
        var submitterId = Guid.NewGuid();
        var approverId = Guid.NewGuid();
        var po = CreateDraftWithOneItem();

        po.Submit(submitterId);
        po.Reject(approverId, "  Price too high  ");
        po.Status.Should().Be(PurchaseOrderStatus.Rejected);
        po.RejectionReason.Should().Be("Price too high");

        po.Reopen();
        po.Status.Should().Be(PurchaseOrderStatus.Draft);
        po.SubmittedBy.Should().BeNull();
        po.RejectionReason.Should().BeNull();

        po.Submit(submitterId);
        po.Status.Should().Be(PurchaseOrderStatus.Submitted);
    }

    [Theory]
    [InlineData(PurchaseOrderStatus.Draft)]
    [InlineData(PurchaseOrderStatus.Submitted)]
    [InlineData(PurchaseOrderStatus.Approved)]
    public void Cancel_FromDraftSubmittedOrApprovedWithoutGr_Succeeds(PurchaseOrderStatus targetStartState)
    {
        var submitterId = Guid.NewGuid();
        var approverId = Guid.NewGuid();
        var po = CreateDraftWithOneItem();

        if (targetStartState is PurchaseOrderStatus.Submitted or PurchaseOrderStatus.Approved)
        {
            po.Submit(submitterId);
        }

        if (targetStartState == PurchaseOrderStatus.Approved)
        {
            po.Approve(approverId, DateTimeOffset.UtcNow);
        }

        po.Cancel(hasGoodsReceipts: false);

        po.Status.Should().Be(PurchaseOrderStatus.Cancelled);
    }

    [Fact]
    public void InvalidTransitions_ThrowDomainConflictException()
    {
        var submitterId = Guid.NewGuid();
        var approverId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        // Approve or reject or reopen directly from Draft
        var draft = CreateDraftWithOneItem();
        draft.Invoking(p => p.Approve(approverId, now)).Should().Throw<DomainConflictException>();
        draft.Invoking(p => p.Reject(approverId, "reason")).Should().Throw<DomainConflictException>();
        draft.Invoking(p => p.Reopen()).Should().Throw<DomainConflictException>();

        // Edit or resubmit after Submitted
        draft.Submit(submitterId);
        draft.Invoking(p => p.UpdateDraft(p.VendorId, p.OrderDate, null, [])).Should().Throw<DomainConflictException>();
        draft.Invoking(p => p.Submit(submitterId)).Should().Throw<DomainConflictException>();
        draft.Invoking(p => p.Reopen()).Should().Throw<DomainConflictException>();

        // Edit, approve, reject, or reopen after Approved
        draft.Approve(approverId, now);
        draft.Invoking(p => p.UpdateDraft(p.VendorId, p.OrderDate, null, [])).Should().Throw<DomainConflictException>();
        draft.Invoking(p => p.Approve(approverId, now)).Should().Throw<DomainConflictException>();
        draft.Invoking(p => p.Reject(approverId, "reason")).Should().Throw<DomainConflictException>();
        draft.Invoking(p => p.Reopen()).Should().Throw<DomainConflictException>();

        // Cancel when hasGoodsReceipts = true or after partial receipt
        draft.Invoking(p => p.Cancel(hasGoodsReceipts: true)).Should().Throw<DomainConflictException>();

        var itemId = draft.Items.Single().Id;
        draft.RecordReceipt(itemId, 2m);
        draft.Invoking(p => p.Cancel(hasGoodsReceipts: false)).Should().Throw<DomainConflictException>();

        // Cancel after Received
        draft.RecordReceipt(itemId, 8m);
        draft.Invoking(p => p.Cancel(hasGoodsReceipts: false)).Should().Throw<DomainConflictException>();
    }

    [Fact]
    public void SegregationOfDuties_BR04_ApproverEqualsSubmitter_ThrowsDomainConflictException()
    {
        var sameUserId = Guid.NewGuid();
        var po = CreateDraftWithOneItem();
        po.Submit(sameUserId);

        po.Invoking(p => p.Approve(sameUserId, DateTimeOffset.UtcNow))
            .Should()
            .Throw<DomainConflictException>()
            .WithMessage("*Segregation of duties*");

        po.Invoking(p => p.Reject(sameUserId, "Self reject"))
            .Should()
            .Throw<DomainConflictException>()
            .WithMessage("*Segregation of duties*");
    }

    [Fact]
    public void Submit_WithoutItems_ThrowsDomainValidationException()
    {
        var po = new PurchaseOrder(
            "PO-2026-000002",
            Guid.NewGuid(),
            new DateOnly(2026, 12, 17),
            null,
            []);

        po.Invoking(p => p.Submit(Guid.NewGuid()))
            .Should()
            .Throw<DomainValidationException>()
            .WithMessage("*at least one item*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_WithoutReason_ThrowsDomainValidationException(string? reason)
    {
        var po = CreateDraftWithOneItem();
        po.Submit(Guid.NewGuid());

        po.Invoking(p => p.Reject(Guid.NewGuid(), reason))
            .Should()
            .Throw<DomainValidationException>()
            .WithMessage("*reason*");
    }
}

