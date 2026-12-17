using FluentAssertions;
using MiniErp.Application.Common.Interfaces;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Application.Features.Vendors;
using MiniErp.Domain.Entities;
using MiniErp.Domain.Exceptions;

namespace MiniErp.UnitTests.Services;

public sealed class VendorServiceTests
{
    private readonly InMemoryVendorRepository _repository = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly VendorService _service;

    public VendorServiceTests()
    {
        _service = new VendorService(
            _repository,
            _unitOfWork,
            new MasterDataQueryValidator(),
            new CreateVendorRequestValidator(),
            new UpdateVendorRequestValidator());
    }

    [Fact]
    public async Task CreateAsync_Should_ThrowDomainConflictException_WhenCodeAlreadyExists()
    {
        await _service.CreateAsync(new CreateVendorRequest("VND-001", "Vendor One", null, null, null));

        var act = () => _service.CreateAsync(new CreateVendorRequest("vnd-001", "Vendor Duplicate", null, null, null));

        await act.Should().ThrowAsync<DomainConflictException>();
    }

    [Fact]
    public async Task GetByIdAsync_Should_ThrowNotFoundException_WhenMissing()
    {
        var act = () => _service.GetByIdAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task DeactivateAsync_Should_SetIsActiveFalse_AndBeIdempotent()
    {
        var created = await _service.CreateAsync(new CreateVendorRequest("VND-002", "Vendor Two", null, null, null));
        var savesAfterCreate = _unitOfWork.SaveCount;

        await _service.DeactivateAsync(created.Id);
        var afterFirstDeactivate = await _service.GetByIdAsync(created.Id);
        afterFirstDeactivate.IsActive.Should().BeFalse();
        _unitOfWork.SaveCount.Should().Be(savesAfterCreate + 1);

        await _service.DeactivateAsync(created.Id);
        _unitOfWork.SaveCount.Should().Be(savesAfterCreate + 1);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class InMemoryVendorRepository : IVendorRepository
    {
        private readonly List<Vendor> _items = [];

        public Task<Vendor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.FirstOrDefault(x => x.Id == id));

        public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.Any(x => x.Code == normalizedCode));

        public Task<(IReadOnlyList<Vendor> Items, int TotalCount)> GetPagedAsync(
            MasterDataQuery query,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Vendor> page = _items
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToList();
            return Task.FromResult((page, _items.Count));
        }

        public Task AddAsync(Vendor vendor, CancellationToken cancellationToken = default)
        {
            _items.Add(vendor);
            return Task.FromResult(Task.CompletedTask);
        }
    }
}

