using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusPret.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CampusPret.Contracts.Tests;

public sealed class CampusPretApiTests(CampusPretApiFactory factory)
    : IClassFixture<CampusPretApiFactory>,
        IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public Task InitializeAsync() => factory.SeedAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Catalogue_et_categories_sont_accessibles_sans_authentification()
    {
        using var client = factory.CreateClient();

        var equipment = await client.GetAsync("/api/equipment");
        var categories = await client.GetAsync("/api/categories");
        var location = await client.GetAsync("/api/locations/1");
        var missingLocation = await client.GetAsync("/api/locations/9999");

        Assert.Equal(HttpStatusCode.OK, equipment.StatusCode);
        Assert.Equal(HttpStatusCode.OK, categories.StatusCode);
        Assert.Equal(HttpStatusCode.OK, location.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingLocation.StatusCode);
        var equipmentItems = await equipment.Content.ReadFromJsonAsync<List<EquipmentResponse>>()
            ?? throw new InvalidOperationException("La réponse du catalogue est vide.");
        var categoryItems = await categories.Content.ReadFromJsonAsync<List<CategoryResponse>>()
            ?? throw new InvalidOperationException("La réponse des catégories est vide.");
        Assert.Single(equipmentItems);
        Assert.Single(categoryItems);
    }

    [Fact]
    public async Task Une_demande_anonyme_est_refusee()
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/loans", ValidRequest(), JsonOptions);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task La_gestion_des_comptes_est_reservee_au_personnel()
    {
        using var client = factory.CreateClient();
        var anonymous = await client.GetAsync("/api/staff/accounts");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        client.DefaultRequestHeaders.Add("X-Test-Role", "user");
        var student = await client.GetAsync("/api/staff/accounts");

        Assert.Equal(HttpStatusCode.Forbidden, student.StatusCode);
    }

    [Fact]
    public async Task Un_etudiant_cree_une_demande_et_ne_peut_pas_traiter_la_file_staff()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "user");
        var create = await client.PostAsJsonAsync("/api/loans", ValidRequest(), JsonOptions);

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.NotNull(create.Headers.Location);
        var loan = await create.Content.ReadFromJsonAsync<LoanResponse>(JsonOptions);
        Assert.NotNull(loan);
        Assert.Equal(LoanStatus.Pending, loan.Status);

        var staffQueue = await client.GetAsync("/api/staff/loans");
        Assert.Equal(HttpStatusCode.Forbidden, staffQueue.StatusCode);

        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", "admin");
        var adminQueue = await client.GetAsync("/api/staff/loans");
        Assert.Equal(HttpStatusCode.OK, adminQueue.StatusCode);
        var loans = await adminQueue.Content.ReadFromJsonAsync<List<LoanResponse>>(JsonOptions)
            ?? throw new InvalidOperationException("La réponse de la file est vide.");
        Assert.Single(loans);
    }

    [Fact]
    public async Task Une_periode_deja_demandee_retourne_un_conflit()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "user");

        var first = await client.PostAsJsonAsync("/api/loans", ValidRequest(), JsonOptions);
        var second = await client.PostAsJsonAsync("/api/loans", ValidRequest(), JsonOptions);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Un_etudiant_sans_claim_sub_utilise_son_nom_utilisateur()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "user");
        client.DefaultRequestHeaders.Add("X-Test-Omit-Sub", "true");

        var create = await client.PostAsJsonAsync("/api/loans", ValidRequest(), JsonOptions);
        var loans = await client.GetAsync("/api/me/loans");

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(HttpStatusCode.OK, loans.StatusCode);
        var items = await loans.Content.ReadFromJsonAsync<List<LoanResponse>>(JsonOptions)
            ?? throw new InvalidOperationException("La réponse des prêts est vide.");
        Assert.Single(items);
    }

    [Fact]
    public async Task Le_personnel_peut_gerer_les_lieux_et_ne_peut_pas_supprimer_un_lieu_utilise()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "user");
        var forbidden = await client.PostAsJsonAsync(
            "/api/staff/locations",
            new CreateLocationRequest { Name = "Annexe" },
            JsonOptions
        );
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", "admin");
        var invalid = await client.PostAsJsonAsync(
            "/api/staff/locations",
            new CreateLocationRequest { Name = "" },
            JsonOptions
        );
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var created = await client.PostAsJsonAsync(
            "/api/staff/locations",
            new CreateLocationRequest { Name = "Annexe" },
            JsonOptions
        );
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        var location = await created.Content.ReadFromJsonAsync<LocationResponse>(JsonOptions);
        Assert.NotNull(location);

        var updated = await client.PutAsJsonAsync(
            $"/api/staff/locations/{location.Id}",
            new UpdateLocationRequest { Name = "Annexe rénovée" },
            JsonOptions
        );
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var renamed = await updated.Content.ReadFromJsonAsync<LocationResponse>(JsonOptions);
        Assert.Equal("Annexe rénovée", renamed?.Name);

        var inUse = await client.DeleteAsync("/api/staff/locations/1");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);

        var deleted = await client.DeleteAsync($"/api/staff/locations/{location.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        var missing = await client.DeleteAsync($"/api/staff/locations/{location.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Le_personnel_peut_modifier_et_supprimer_un_equipement_sans_historique()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "admin");

        var update = await client.PutAsJsonAsync(
            "/api/staff/equipment/1",
            new UpdateEquipmentRequest
            {
                Name = "Adaptateur renommé",
                Description = "Description modifiée.",
                CategoryId = 1,
                LocationId = 1,
            },
            JsonOptions
        );
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<EquipmentResponse>(JsonOptions);
        Assert.Equal("Adaptateur renommé", updated?.Name);
        Assert.Equal(1, updated?.CategoryId);
        Assert.Equal(1, updated?.LocationId);

        var create = await client.PostAsJsonAsync(
            "/api/staff/equipment",
            new CreateEquipmentRequest
            {
                Name = "Équipement temporaire",
                Description = "À supprimer.",
                CategoryId = 1,
                LocationId = 1,
            },
            JsonOptions
        );
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<EquipmentResponse>(JsonOptions);
        Assert.NotNull(created);

        var deleted = await client.DeleteAsync($"/api/staff/equipment/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", "user");
        var loan = await client.PostAsJsonAsync("/api/loans", ValidRequest(), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, loan.StatusCode);

        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", "admin");
        var inUse = await client.DeleteAsync("/api/staff/equipment/1");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
    }

    private static CreateLoanRequest ValidRequest()
    {
        var start = DateTimeOffset.UtcNow.Date.AddDays(1);
        return new CreateLoanRequest
        {
            EquipmentId = 1,
            StartsAt = start,
            EndsAt = start.AddDays(2),
        };
    }
}
