using CampusPret.Contracts;

namespace CampusPret.ApiService.Services;

public interface IEquipmentService
{
    Task<IReadOnlyList<EquipmentResponse>> GetCatalogAsync(int? categoryId, CancellationToken ct);
    Task<EquipmentResponse?> GetByIdAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(CancellationToken ct);
    Task<IReadOnlyList<LocationResponse>> GetLocationsAsync(CancellationToken ct);
    Task<LocationResponse?> GetLocationByIdAsync(int id, CancellationToken ct);
    Task<EquipmentResponse?> CreateAsync(CreateEquipmentRequest request, CancellationToken ct);
    Task<EquipmentResponse?> UpdateAsync(
        int id,
        UpdateEquipmentRequest request,
        CancellationToken ct
    );
    Task<EquipmentDeleteResult> DeleteAsync(int id, CancellationToken ct);
    Task<LocationResponse> CreateLocationAsync(CreateLocationRequest request, CancellationToken ct);
    Task<LocationResponse?> UpdateLocationAsync(
        int id,
        UpdateLocationRequest request,
        CancellationToken ct
    );
    Task<LocationDeleteResult> DeleteLocationAsync(int id, CancellationToken ct);
}

public enum LocationDeleteResult
{
    Deleted,
    NotFound,
    InUse,
}

public enum EquipmentDeleteResult
{
    Deleted,
    NotFound,
    HasLoans,
}
