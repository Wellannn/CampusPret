using System.Security.Claims;
using CampusPret.ApiService.Services;
using CampusPret.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CampusPret.ApiService.Endpoints;

public static class LoanEndpoints
{
    public static WebApplication MapLoanEndpoints(this WebApplication app)
    {
        app.MapGet(
                "/api/me/loans",
                async Task<Results<Ok<IReadOnlyList<LoanResponse>>, UnauthorizedHttpResult>> (
                    ClaimsPrincipal user,
                    ILoanService service,
                    ILoggerFactory loggerFactory,
                    CancellationToken ct
                ) =>
                {
                    var subject = GetSubject(user);
                    return subject is null
                        ? MissingSubject(
                            loggerFactory.CreateLogger("CampusPret.ApiService.LoanEndpoints"),
                            user
                        )
                        : TypedResults.Ok(await service.GetForUserAsync(subject, ct));
                }
            )
            .RequireAuthorization("Student")
            .WithName("GetMyLoans")
            .WithSummary("List the current user's loan requests")
            .WithDescription("Only returns loans belonging to the authenticated user.")
            .Produces<IReadOnlyList<LoanResponse>>();

        app.MapGet(
                "/api/staff/loans",
                async Task<Ok<IReadOnlyList<LoanResponse>>> (
                    ILoanService service,
                    CancellationToken ct
                ) => TypedResults.Ok(await service.GetAllAsync(ct))
            )
            .RequireAuthorization("Staff")
            .WithName("GetAllLoans")
            .WithSummary("List all loan requests")
            .WithDescription("Staff-only queue for reviewing and processing loans.")
            .Produces<IReadOnlyList<LoanResponse>>();

        app.MapPost(
                "/api/loans",
                async Task<
                    Results<
                        Created<LoanResponse>,
                        ValidationProblem,
                        NotFound,
                        Conflict<ProblemDetails>,
                        UnauthorizedHttpResult
                    >
                > (
                    CreateLoanRequest request,
                    ClaimsPrincipal user,
                    IValidator<CreateLoanRequest> validator,
                    ILoanService service,
                    CancellationToken ct
                ) =>
                {
                    var subject = GetSubject(user);
                    if (subject is null)
                        return TypedResults.Unauthorized();

                    var validation = await validator.ValidateAsync(request, ct);
                    if (!validation.IsValid)
                        return TypedResults.ValidationProblem(validation.ToDictionary());

                    var result = await service.CreateAsync(
                        request,
                        subject,
                        user.FindFirstValue("preferred_username") ?? subject,
                        user.FindFirstValue("email") ?? "",
                        ct
                    );
                    if (result.EquipmentNotFound)
                        return TypedResults.NotFound();
                    if (result.Conflict)
                        return TypedResults.Conflict(
                            new ProblemDetails
                            {
                                Title = "Période indisponible",
                                Detail =
                                    "Cet équipement est déjà demandé ou réservé pour cette période.",
                                Status = StatusCodes.Status409Conflict,
                            }
                        );

                    var loan = result.Loan
                        ?? throw new InvalidOperationException(
                            "La création n'a retourné aucun prêt."
                        );
                    return TypedResults.Created($"/api/me/loans/{loan.Id}", loan);
                }
            )
            .RequireAuthorization("Student")
            .WithName("CreateLoan")
            .WithSummary("Request an equipment loan")
            .WithDescription(
                "Creates a pending request when the item is available for that period."
            )
            .Produces<LoanResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        app.MapPatch("/api/staff/loans/{id:int}/status", UpdateLoanStatusAsync)
            .RequireAuthorization("Staff")
            .WithName("UpdateLoanStatus")
            .WithSummary("Process a loan request")
            .WithDescription(
                "Staff may approve or decline a pending request, then mark it returned."
            )
            .Produces<LoanResponse>()
            .Produces(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        return app;
    }

    private static string? GetSubject(ClaimsPrincipal user) =>
        user.FindFirstValue("sub")
        ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? user.FindFirstValue("preferred_username");

    private static UnauthorizedHttpResult MissingSubject(ILogger logger, ClaimsPrincipal user)
    {
        logger.LogWarning(
            "Authenticated user has no sub claim. Available claim types: {ClaimTypes}",
            string.Join(", ", user.Claims.Select(claim => claim.Type))
        );
        return TypedResults.Unauthorized();
    }

    private static async Task<
        Results<Ok<LoanResponse>, NotFound, Conflict<ProblemDetails>>
    > UpdateLoanStatusAsync(
        int id,
        UpdateLoanStatusRequest request,
        ILoanService service,
        CancellationToken ct
    )
    {
        var result = await service.UpdateStatusAsync(id, request.Status, ct);
        if (result.NotFound)
            return TypedResults.NotFound();
        if (result.Conflict)
            return TypedResults.Conflict(
                new ProblemDetails
                {
                    Title = "Transition de statut invalide",
                    Detail =
                        "Un prêt en attente peut être accepté ou refusé; un prêt accepté peut être marqué comme rendu.",
                    Status = StatusCodes.Status409Conflict,
                }
            );

        var loan = result.Loan
            ?? throw new InvalidOperationException("La mise à jour n'a retourné aucun prêt.");
        return TypedResults.Ok(loan);
    }
}
