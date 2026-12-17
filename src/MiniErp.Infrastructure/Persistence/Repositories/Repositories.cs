using Microsoft.EntityFrameworkCore;
using MiniErp.Application.Common.Interfaces.Repositories;
using MiniErp.Application.Common.Models;
using MiniErp.Domain.Entities;

namespace MiniErp.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _dbContext;

    public UserRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<User?> GetByUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Username == normalizedUsername, cancellationToken);
    }
}

public sealed class VendorRepository : IVendorRepository
{
    private readonly AppDbContext _dbContext;

    public VendorRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Vendor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Vendors.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
    {
        return _dbContext.Vendors.AnyAsync(x => x.Code == normalizedCode, cancellationToken);
    }

    public async Task<(IReadOnlyList<Vendor> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.Vendors.AsNoTracking().AsQueryable();

        if (query.IsActive.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            dbQuery = dbQuery.Where(x =>
                EF.Functions.ILike(x.Code, pattern) ||
                EF.Functions.ILike(x.Name, pattern));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);
        var items = await dbQuery
            .OrderBy(x => x.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(Vendor vendor, CancellationToken cancellationToken = default)
    {
        await _dbContext.Vendors.AddAsync(vendor, cancellationToken);
    }
}

public sealed class MaterialRepository : IMaterialRepository
{
    private readonly AppDbContext _dbContext;

    public MaterialRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Material?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Materials.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
    {
        return _dbContext.Materials.AnyAsync(x => x.Code == normalizedCode, cancellationToken);
    }

    public async Task<(IReadOnlyList<Material> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.Materials.AsNoTracking().AsQueryable();

        if (query.IsActive.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            dbQuery = dbQuery.Where(x =>
                EF.Functions.ILike(x.Code, pattern) ||
                EF.Functions.ILike(x.Description, pattern));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);
        var items = await dbQuery
            .OrderBy(x => x.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(Material material, CancellationToken cancellationToken = default)
    {
        await _dbContext.Materials.AddAsync(material, cancellationToken);
    }
}

public sealed class WarehouseRepository : IWarehouseRepository
{
    private readonly AppDbContext _dbContext;

    public WarehouseRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Warehouses.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
    {
        return _dbContext.Warehouses.AnyAsync(x => x.Code == normalizedCode, cancellationToken);
    }

    public async Task<(IReadOnlyList<Warehouse> Items, int TotalCount)> GetPagedAsync(
        MasterDataQuery query,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = _dbContext.Warehouses.AsNoTracking().AsQueryable();

        if (query.IsActive.HasValue)
        {
            dbQuery = dbQuery.Where(x => x.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            dbQuery = dbQuery.Where(x =>
                EF.Functions.ILike(x.Code, pattern) ||
                EF.Functions.ILike(x.Name, pattern));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);
        var items = await dbQuery
            .OrderBy(x => x.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(Warehouse warehouse, CancellationToken cancellationToken = default)
    {
        await _dbContext.Warehouses.AddAsync(warehouse, cancellationToken);
    }
}

