using FluentAssertions;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Enums;
using MiniErp.Domain.Exceptions;

namespace MiniErp.UnitTests.Domain;

public sealed class MasterDataEntityTests
{
    [Fact]
    public void Vendor_Should_NormalizeCodeAndOptionalFields_AndSupportSoftDelete()
    {
        var vendor = new Vendor(" vnd-01 ", " PT Vendor ", "  info@vendor.com ", "  ", null);

        vendor.Code.Should().Be("VND-01");
        vendor.Name.Should().Be("PT Vendor");
        vendor.Email.Should().Be("info@vendor.com");
        vendor.Phone.Should().BeNull();
        vendor.IsActive.Should().BeTrue();

        vendor.Update("PT Vendor Baru", "new@vendor.com", "021-1234", "Jakarta");
        vendor.Name.Should().Be("PT Vendor Baru");
        vendor.Email.Should().Be("new@vendor.com");
        vendor.Phone.Should().Be("021-1234");
        vendor.Address.Should().Be("Jakarta");

        vendor.Deactivate();
        vendor.IsActive.Should().BeFalse();

        vendor.Activate();
        vendor.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Material_Should_NormalizeCodeAndUom_AndRejectNegativeStandardPrice()
    {
        var material = new Material(" mat-01 ", " Steel Pipe ", " pcs ", 15000m);

        material.Code.Should().Be("MAT-01");
        material.Description.Should().Be("Steel Pipe");
        material.BaseUom.Should().Be("PCS");
        material.StandardPrice.Should().Be(15000m);

        var negativeAction = () => material.Update("Steel Pipe", "PCS", -1m);
        negativeAction.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Warehouse_Should_NormalizeCode_AndSupportUpdateAndDeactivate()
    {
        var warehouse = new Warehouse(" wh-jkt ", " Gudang Jakarta ");

        warehouse.Code.Should().Be("WH-JKT");
        warehouse.Name.Should().Be("Gudang Jakarta");
        warehouse.IsActive.Should().BeTrue();

        warehouse.Update("Gudang Cikarang");
        warehouse.Name.Should().Be("Gudang Cikarang");

        warehouse.Deactivate();
        warehouse.IsActive.Should().BeFalse();
    }

    [Fact]
    public void User_Should_NormalizeUsernameLowercase()
    {
        var user = new User(" AdminUser ", "hashed-secret", UserRole.Admin);

        user.Username.Should().Be("adminuser");
        user.Role.Should().Be(UserRole.Admin);
        user.IsActive.Should().BeTrue();
    }
}

