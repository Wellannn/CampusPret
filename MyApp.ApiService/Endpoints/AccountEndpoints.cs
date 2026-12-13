using CampusPret.ApiService.Services;
using CampusPret.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusPret.ApiService.Endpoints;

public static class AccountEndpoints
{
    public static WebApplication MapAccountEndpoints(this WebApplication app)
    {
        app.MapGet(
                "/api/staff/accounts",
                async Task<Ok<IReadOnlyList<AccountResponse>>> (
                    IAccountManagementService service,
                    CancellationToken ct
                ) => TypedResults.Ok(await service.GetAccountsAsync(ct))
            )
            .RequireAuthorization("Staff")
            .WithName("GetStaffAccounts")
            .WithSummary("List accounts")
            .WithDescription("Staff-only list of CampusPrêt accounts and their application roles.")
            .Produces<IReadOnlyList<AccountResponse>>();

        app.MapGet(
                "/api/staff/accounts/{id}",
                async Task<Results<Ok<AccountResponse>, NotFound>> (
                    string id,
                    IAccountManagementService service,
                    CancellationToken ct
                ) =>
                {
                    var account = await service.GetAccountAsync(id, ct);
                    return account is null ? TypedResults.NotFound() : TypedResults.Ok(account);
                }
            )
            .RequireAuthorization("Staff")
            .WithName("GetStaffAccount")
            .WithSummary("Get an account")
            .WithDescription("Returns a single CampusPrêt account to authorized staff.")
            .Produces<AccountResponse>()
            .Produces(StatusCodes.Status404NotFound);

        app.MapPost(
                "/api/staff/accounts",
                async Task<Results<Created<AccountResponse>, ValidationProblem, Conflict>> (
                    CreateAccountRequest request,
                    IValidator<CreateAccountRequest> validator,
                    IAccountManagementService service,
                    CancellationToken ct
                ) =>
                {
                    var validation = await validator.ValidateAsync(request, ct);
                    if (!validation.IsValid)
                        return TypedResults.ValidationProblem(validation.ToDictionary());

                    var result = await service.CreateAccountAsync(request, ct);
                    if (result.Status == AccountOperationStatus.Conflict)
                        return TypedResults.Conflict();

                    var account = result.Value
                        ?? throw new InvalidOperationException(
                            "Account creation completed without returning an account."
                        );
                    return TypedResults.Created($"/api/staff/accounts/{account.Id}", account);
                }
            )
            .RequireAuthorization("Staff")
            .WithName("CreateStaffAccount")
            .WithSummary("Create an account")
            .WithDescription(
                "Creates a user account with a temporary password and optional admin role."
            )
            .Produces<AccountResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status409Conflict);

        app.MapPut(
                "/api/staff/accounts/{id}",
                async Task<
                    Results<
                        Ok<AccountResponse>,
                        ValidationProblem,
                        NotFound,
                        Conflict,
                        ForbidHttpResult
                    >
                > (
                    string id,
                    UpdateAccountRequest request,
                    HttpContext context,
                    IValidator<UpdateAccountRequest> validator,
                    IAccountManagementService service,
                    CancellationToken ct
                ) =>
                {
                    var validation = await validator.ValidateAsync(request, ct);
                    if (!validation.IsValid)
                        return TypedResults.ValidationProblem(validation.ToDictionary());

                    var actorUsername = context.User.Identity?.Name;
                    if (string.IsNullOrWhiteSpace(actorUsername))
                        return TypedResults.Forbid();

                    var result = await service.UpdateAccountAsync(id, request, actorUsername, ct);
                    return result.Status switch
                    {
                        AccountOperationStatus.Success when result.Value is not null =>
                            TypedResults.Ok(result.Value),
                        AccountOperationStatus.NotFound => TypedResults.NotFound(),
                        AccountOperationStatus.Conflict or AccountOperationStatus.Protected =>
                            TypedResults.Conflict(),
                        _ => throw new InvalidOperationException(
                            $"Unexpected account update result: {result.Status}."
                        ),
                    };
                }
            )
            .RequireAuthorization("Staff")
            .WithName("UpdateStaffAccount")
            .WithSummary("Update an account")
            .WithDescription(
                "Updates account details, enabled state and user/admin roles. Self-lockout and removal of the last active admin are blocked."
            )
            .Produces<AccountResponse>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status403Forbidden);

        app.MapDelete(
                "/api/staff/accounts/{id}",
                async Task<Results<NoContent, NotFound, Conflict, ForbidHttpResult>> (
                    string id,
                    HttpContext context,
                    IAccountManagementService service,
                    CancellationToken ct
                ) =>
                {
                    var actorUsername = context.User.Identity?.Name;
                    if (string.IsNullOrWhiteSpace(actorUsername))
                        return TypedResults.Forbid();

                    var result = await service.DeleteAccountAsync(id, actorUsername, ct);
                    return result switch
                    {
                        AccountOperationStatus.Success => TypedResults.NoContent(),
                        AccountOperationStatus.NotFound => TypedResults.NotFound(),
                        AccountOperationStatus.Conflict or AccountOperationStatus.Protected =>
                            TypedResults.Conflict(),
                        _ => throw new InvalidOperationException(
                            $"Unexpected account deletion result: {result}."
                        ),
                    };
                }
            )
            .RequireAuthorization("Staff")
            .WithName("DeleteStaffAccount")
            .WithSummary("Delete an account")
            .WithDescription(
                "Deletes an account unless it is the current admin or the last active admin."
            )
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status403Forbidden);

        return app;
    }
}
