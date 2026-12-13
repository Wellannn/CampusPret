using System.Linq.Expressions;
using CampusPret.Contracts;
using CampusPret.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusPret.ApiService.Services;

public sealed class EquipmentService(CampusPretDbContext db, IInventoryNotifier inventoryNotifier)
    : IEquipmentService
{
    public async Task<IReadOnlyList<EquipmentResponse>> GetCatalogAsync(
        int? categoryId,
        CancellationToken ct
    )
    {
        var query = db.Equipment.AsNoTracking();
        if (categoryId is not null)
            query = query.Where(item => item.CategoryId == categoryId);

        return await query
            .OrderBy(item => item.Name)
            .Select(CatalogProjection(DateTimeOffset.UtcNow))
            .ToListAsync(ct);
    }

    public async Task<EquipmentResponse?> GetByIdAsync(int id, CancellationToken ct) =>
        await db
            .Equipment.AsNoTracking()
            .Where(item => item.Id == id)
            .Select(CatalogProjection(DateTimeOffset.UtcNow))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(CancellationToken ct) =>
        await db
            .Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new CategoryResponse(category.Id, category.Name))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LocationResponse>> GetLocationsAsync(CancellationToken ct) =>
        await db
            .Locations.AsNoTracking()
            .OrderBy(location => location.Name)
            .Select(location => new LocationResponse(location.Id, location.Name))
            .ToListAsync(ct);

    public async Task<LocationResponse?> GetLocationByIdAsync(int id, CancellationToken ct) =>
        await db
            .Locations.AsNoTracking()
            .Where(location => location.Id == id)
            .Select(location => new LocationResponse(location.Id, location.Name))
            .SingleOrDefaultAsync(ct);

    public async Task<LocationResponse> CreateLocationAsync(
        CreateLocationRequest request,
        CancellationToken ct
    )
    {
        var location = new Location { Name = request.Name.Trim() };
        db.Locations.Add(location);
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);
        return new LocationResponse(location.Id, location.Name);
    }

    public async Task<LocationResponse?> UpdateLocationAsync(
        int id,
        UpdateLocationRequest request,
        CancellationToken ct
    )
    {
        var location = await db.Locations.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (location is null)
            return null;

        location.Name = request.Name.Trim();
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);
        return new LocationResponse(location.Id, location.Name);
    }

    public async Task<LocationDeleteResult> DeleteLocationAsync(int id, CancellationToken ct)
    {
        var location = await db.Locations.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (location is null)
            return LocationDeleteResult.NotFound;

        if (await db.Equipment.AnyAsync(item => item.LocationId == id, ct))
            return LocationDeleteResult.InUse;

        db.Locations.Remove(location);
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);
        return LocationDeleteResult.Deleted;
    }

    public async Task<EquipmentResponse?> CreateAsync(
        CreateEquipmentRequest request,
        CancellationToken ct
    )
    {
        if (
            !await db.Categories.AnyAsync(category => category.Id == request.CategoryId, ct)
            || !await db.Locations.AnyAsync(location => location.Id == request.LocationId, ct)
        )
            return null;

        var equipment = new Equipment
        {
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            CategoryId = request.CategoryId,
            LocationId = request.LocationId,
        };
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);
        return await GetByIdAsync(equipment.Id, ct);
    }

    public async Task<EquipmentResponse?> UpdateAsync(
        int id,
        UpdateEquipmentRequest request,
        CancellationToken ct
    )
    {
        var equipment = await db.Equipment.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (
            equipment is null
            || !await db.Categories.AnyAsync(category => category.Id == request.CategoryId, ct)
            || !await db.Locations.AnyAsync(location => location.Id == request.LocationId, ct)
        )
            return null;

        equipment.Name = request.Name.Trim();
        equipment.Description = request.Description.Trim();
        equipment.CategoryId = request.CategoryId;
        equipment.LocationId = request.LocationId;
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<EquipmentDeleteResult> DeleteAsync(int id, CancellationToken ct)
    {
        var equipment = await db.Equipment.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (equipment is null)
            return EquipmentDeleteResult.NotFound;

        if (await db.Loans.AnyAsync(loan => loan.EquipmentId == id, ct))
            return EquipmentDeleteResult.HasLoans;

        db.Equipment.Remove(equipment);
        await db.SaveChangesAsync(ct);
        await inventoryNotifier.NotifyChangedAsync(ct);
        return EquipmentDeleteResult.Deleted;
    }

    private static Expression<Func<Equipment, EquipmentResponse>> CatalogProjection(
        DateTimeOffset now
    ) =>
        item => new EquipmentResponse(
            item.Id,
            item.Name,
            item.Description,
            item.Category.Name,
            item.Location.Name,
            !item.Loans.Any(loan =>
                (
                    loan.Status == nameof(LoanStatus.Pending)
                    || loan.Status == nameof(LoanStatus.Approved)
                )
                && loan.StartsAt <= now
                && loan.EndsAt > now
            )
        )
        {
            CategoryId = item.CategoryId,
            LocationId = item.LocationId,
        };
}
