using CampusPret.ApiService.Services;
using CampusPret.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusPret.ApiService.Endpoints;

public static class EquipmentEndpoints
{
    public static WebApplication MapEquipmentEndpoints(this WebApplication app)
    {
        app.MapGet(
                "/api/equipment",
                async Task<Ok<IReadOnlyList<EquipmentResponse>>> (
                    int? categoryId,
                    IEquipmentService service,
                    CancellationToken ct
                ) => TypedResults.Ok(await service.GetCatalogAsync(categoryId, ct))
            )
            .WithName("GetEquipmentCatalog")
            .WithSummary("Browse the public equipment catalog")
            .WithDescription("Returns equipment, its category and pickup location.")
            .Produces<IReadOnlyList<EquipmentResponse>>();

        app.MapGet(
                "/api/equipment/{id:int}",
                async Task<Results<Ok<EquipmentResponse>, NotFound>> (
                    int id,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var equipment = await service.GetByIdAsync(id, ct);
                    return equipment is null ? TypedResults.NotFound() : TypedResults.Ok(equipment);
                }
            )
            .WithName("GetEquipmentById")
            .WithSummary("Get one equipment item")
            .WithDescription("Returns a single catalog item or 404 when it does not exist.")
            .Produces<EquipmentResponse>()
            .Produces(StatusCodes.Status404NotFound);

        app.MapGet(
                "/api/categories",
                async Task<Ok<IReadOnlyList<CategoryResponse>>> (
                    IEquipmentService service,
                    CancellationToken ct
                ) => TypedResults.Ok(await service.GetCategoriesAsync(ct))
            )
            .WithName("GetEquipmentCategories")
            .WithSummary("List equipment categories")
            .WithDescription("Returns categories available for catalog filtering.")
            .Produces<IReadOnlyList<CategoryResponse>>();

        app.MapGet(
                "/api/locations",
                async Task<Ok<IReadOnlyList<LocationResponse>>> (
                    IEquipmentService service,
                    CancellationToken ct
                ) => TypedResults.Ok(await service.GetLocationsAsync(ct))
            )
            .WithName("GetPickupLocations")
            .WithSummary("List equipment pickup locations")
            .WithDescription("Returns the pickup points shown in the public catalog.")
            .Produces<IReadOnlyList<LocationResponse>>();

        app.MapGet(
                "/api/locations/{id:int}",
                async Task<Results<Ok<LocationResponse>, NotFound>> (
                    int id,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var location = await service.GetLocationByIdAsync(id, ct);
                    return location is null ? TypedResults.NotFound() : TypedResults.Ok(location);
                }
            )
            .WithName("GetPickupLocationById")
            .WithSummary("Get a pickup location")
            .WithDescription("Returns a pickup location or 404 when it does not exist.")
            .Produces<LocationResponse>()
            .Produces(StatusCodes.Status404NotFound);

        app.MapPost(
                "/api/staff/locations",
                async Task<Results<Created<LocationResponse>, ValidationProblem>> (
                    CreateLocationRequest request,
                    IValidator<CreateLocationRequest> validator,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var validation = await validator.ValidateAsync(request, ct);
                    if (!validation.IsValid)
                        return TypedResults.ValidationProblem(validation.ToDictionary());

                    var location = await service.CreateLocationAsync(request, ct);
                    return TypedResults.Created($"/api/locations/{location.Id}", location);
                }
            )
            .RequireAuthorization("Staff")
            .WithName("CreatePickupLocation")
            .WithSummary("Add a pickup location")
            .WithDescription("Staff-only endpoint for adding a location to the catalog.")
            .Produces<LocationResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        app.MapPut(
                "/api/staff/locations/{id:int}",
                async Task<Results<Ok<LocationResponse>, ValidationProblem, NotFound>> (
                    int id,
                    UpdateLocationRequest request,
                    IValidator<UpdateLocationRequest> validator,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var validation = await validator.ValidateAsync(request, ct);
                    if (!validation.IsValid)
                        return TypedResults.ValidationProblem(validation.ToDictionary());

                    var location = await service.UpdateLocationAsync(id, request, ct);
                    return location is null ? TypedResults.NotFound() : TypedResults.Ok(location);
                }
            )
            .RequireAuthorization("Staff")
            .WithName("UpdatePickupLocation")
            .WithSummary("Rename a pickup location")
            .WithDescription("Staff-only endpoint for changing a location's display name.")
            .Produces<LocationResponse>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound);

        app.MapDelete(
                "/api/staff/locations/{id:int}",
                async Task<Results<NoContent, NotFound, Conflict>> (
                    int id,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var result = await service.DeleteLocationAsync(id, ct);
                    return result switch
                    {
                        LocationDeleteResult.Deleted => TypedResults.NoContent(),
                        LocationDeleteResult.NotFound => TypedResults.NotFound(),
                        LocationDeleteResult.InUse => TypedResults.Conflict(),
                        _ => throw new InvalidOperationException(
                            $"Unexpected location deletion result: {result}."
                        ),
                    };
                }
            )
            .RequireAuthorization("Staff")
            .WithName("DeletePickupLocation")
            .WithSummary("Delete a pickup location")
            .WithDescription(
                "Staff-only endpoint. A location assigned to equipment cannot be deleted."
            )
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        app.MapPost(
                "/api/staff/equipment",
                async Task<Results<Created<EquipmentResponse>, ValidationProblem, NotFound>> (
                    CreateEquipmentRequest request,
                    IValidator<CreateEquipmentRequest> validator,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var validation = await validator.ValidateAsync(request, ct);
                    if (!validation.IsValid)
                        return TypedResults.ValidationProblem(validation.ToDictionary());

                    var equipment = await service.CreateAsync(request, ct);
                    return equipment is null
                        ? TypedResults.NotFound()
                        : TypedResults.Created($"/api/equipment/{equipment.Id}", equipment);
                }
            )
            .RequireAuthorization("Staff")
            .WithName("CreateEquipment")
            .WithSummary("Add equipment to the catalog")
            .WithDescription("Staff-only endpoint. Category and location must already exist.")
            .Produces<EquipmentResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound);

        app.MapPut(
                "/api/staff/equipment/{id:int}",
                async Task<Results<Ok<EquipmentResponse>, ValidationProblem, NotFound>> (
                    int id,
                    UpdateEquipmentRequest request,
                    IValidator<UpdateEquipmentRequest> validator,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var validation = await validator.ValidateAsync(request, ct);
                    if (!validation.IsValid)
                        return TypedResults.ValidationProblem(validation.ToDictionary());

                    var equipment = await service.UpdateAsync(id, request, ct);
                    return equipment is null ? TypedResults.NotFound() : TypedResults.Ok(equipment);
                }
            )
            .RequireAuthorization("Staff")
            .WithName("UpdateEquipment")
            .WithSummary("Update catalog details")
            .WithDescription("Staff-only endpoint for changing an item's details and location.")
            .Produces<EquipmentResponse>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound);

        app.MapDelete(
                "/api/staff/equipment/{id:int}",
                async Task<Results<NoContent, NotFound, Conflict>> (
                    int id,
                    IEquipmentService service,
                    CancellationToken ct
                ) =>
                {
                    var result = await service.DeleteAsync(id, ct);
                    return result switch
                    {
                        EquipmentDeleteResult.Deleted => TypedResults.NoContent(),
                        EquipmentDeleteResult.NotFound => TypedResults.NotFound(),
                        EquipmentDeleteResult.HasLoans => TypedResults.Conflict(),
                        _ => throw new InvalidOperationException(
                            $"Unexpected equipment deletion result: {result}."
                        ),
                    };
                }
            )
            .RequireAuthorization("Staff")
            .WithName("DeleteEquipment")
            .WithSummary("Remove equipment from the catalog")
            .WithDescription(
                "Staff-only endpoint. Equipment with any loan history cannot be deleted."
            )
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        return app;
    }
}
