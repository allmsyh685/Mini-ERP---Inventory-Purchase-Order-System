using FluentAssertions;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.Auth;
using MiniErp.Application.Features.Materials;
using MiniErp.Application.Features.Vendors;
using MiniErp.Application.Features.Warehouses;

namespace MiniErp.UnitTests.Validators;

public sealed class MasterDataValidatorTests
{
    [Fact]
    public void CreateVendorValidator_Should_Pass_WhenRequestIsValid()
    {
        var validator = new CreateVendorRequestValidator();
        var request = new CreateVendorRequest(
            "VND-001",
            "PT Maju Jaya",
            "sales@majujaya.co.id",
            "+62-21-5550100",
            "Jl. Industri No. 10, Jakarta");

        var result = validator.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "Valid Name", "valid@example.com")]
    [InlineData("   ", "Valid Name", "valid@example.com")]
    [InlineData("INVALID CODE!", "Valid Name", "valid@example.com")]
    [InlineData("VND-001", "", "valid@example.com")]
    [InlineData("VND-001", "Valid Name", "not-an-email")]
    public void CreateVendorValidator_Should_Fail_WhenRequiredOrFormatInvalid(
        string code,
        string name,
        string email)
    {
        var validator = new CreateVendorRequestValidator();
        var request = new CreateVendorRequest(code, name, email, null, null);

        var result = validator.Validate(request);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateVendorValidator_Should_Fail_WhenFieldsExceedMaxLength()
    {
        var validator = new CreateVendorRequestValidator();
        var request = new CreateVendorRequest(
            new string('A', 51),
            new string('B', 201),
            $"{new string('c', 195)}@test.com",
            new string('1', 51),
            new string('D', 501));

        var result = validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Select(e => e.PropertyName).Should().Contain(["Code", "Name", "Email", "Phone", "Address"]);
    }

    [Fact]
    public void UpdateVendorValidator_Should_Fail_WhenEmailFormatIsInvalid()
    {
        var validator = new UpdateVendorRequestValidator();
        var request = new UpdateVendorRequest("PT Updated", "invalid-email", null, null);

        var result = validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(UpdateVendorRequest.Email));
    }

    [Fact]
    public void CreateMaterialValidator_Should_Pass_WhenPriceIsZeroOrPositive()
    {
        var validator = new CreateMaterialRequestValidator();

        validator.Validate(new CreateMaterialRequest("MAT-001", "Steel Plate", "KG", 0m)).IsValid.Should().BeTrue();
        validator.Validate(new CreateMaterialRequest("MAT-002", "Bolt M8", "EA", 2500.50m)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "Desc", "EA", 10)]
    [InlineData("MAT-001", "", "EA", 10)]
    [InlineData("MAT-001", "Desc", "", 10)]
    [InlineData("MAT-001", "Desc", "EA", -0.01)]
    public void CreateMaterialValidator_Should_Fail_WhenFieldsOrPriceInvalid(
        string code,
        string description,
        string baseUom,
        decimal standardPrice)
    {
        var validator = new CreateMaterialRequestValidator();
        var result = validator.Validate(new CreateMaterialRequest(code, description, baseUom, standardPrice));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateWarehouseValidator_Should_Fail_WhenCodeOrNameEmptyOrTooLong()
    {
        var validator = new CreateWarehouseRequestValidator();

        validator.Validate(new CreateWarehouseRequest("", "Main Warehouse")).IsValid.Should().BeFalse();
        validator.Validate(new CreateWarehouseRequest("WH-01", "")).IsValid.Should().BeFalse();
        validator.Validate(new CreateWarehouseRequest(new string('W', 51), new string('N', 201))).IsValid.Should().BeFalse();
        validator.Validate(new CreateWarehouseRequest("WH-01", "Main Warehouse")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void LoginRequestValidator_Should_Fail_WhenCredentialsMissing()
    {
        var validator = new LoginRequestValidator();

        validator.Validate(new LoginRequest("", "secret")).IsValid.Should().BeFalse();
        validator.Validate(new LoginRequest("admin", "")).IsValid.Should().BeFalse();
        validator.Validate(new LoginRequest("admin", "secret")).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void MasterDataQueryValidator_Should_Fail_WhenPagingOutOfRange(int page, int pageSize)
    {
        var validator = new MasterDataQueryValidator();
        var result = validator.Validate(new MasterDataQuery { Page = page, PageSize = pageSize });

        result.IsValid.Should().BeFalse();
    }
}

