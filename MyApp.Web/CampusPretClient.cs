using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusPret.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CampusPret.Web;

public sealed record LoanSubmissionResult(
    LoanResponse? Loan,
    Dictionary<string, string[]>? ValidationErrors,
    string? Error
);

public sealed class CampusPretClient(HttpClient http, IHttpContextAccessor contexts)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<List<EquipmentResponse>> GetCatalogAsync(
        int? categoryId,
        CancellationToken ct
    )
    {
        var uri = categoryId is null ? "/api/equipment" : $"/api/equipment?categoryId={categoryId}";
        using var response = await http.GetAsync(uri, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<EquipmentResponse>>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Réponse du catalogue vide.");
    }

    public async Task<EquipmentResponse?> GetEquipmentAsync(int id, CancellationToken ct)
    {
        using var response = await http.GetAsync($"/api/equipment/{id}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EquipmentResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Réponse d'équipement vide.");
    }

    public async Task<List<CategoryResponse>> GetCategoriesAsync(CancellationToken ct)
    {
        using var response = await http.GetAsync("/api/categories", ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<CategoryResponse>>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Réponse de catégories vide.");
    }

    public async Task<List<LocationResponse>> GetLocationsAsync(CancellationToken ct)
    {
        using var response = await http.GetAsync("/api/locations", ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<LocationResponse>>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Réponse de lieux vide.");
    }

    public Task<List<LoanResponse>> GetMyLoansAsync(CancellationToken ct) =>
        GetAuthorizedAsync<List<LoanResponse>>(HttpMethod.Get, "/api/me/loans", null, ct);

    public Task<List<LoanResponse>> GetAllLoansAsync(CancellationToken ct) =>
        GetAuthorizedAsync<List<LoanResponse>>(HttpMethod.Get, "/api/staff/loans", null, ct);

    public async Task<LoanSubmissionResult> CreateLoanAsync(
        CreateLoanRequest request,
        CancellationToken ct
    )
    {
        using var message = await AuthorizedRequestAsync(HttpMethod.Post, "/api/loans");
        message.Content = JsonContent.Create(request, options: JsonOptions);
        using var response = await http.SendAsync(message, ct);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(
                JsonOptions,
                ct
            );
            return new LoanSubmissionResult(
                null,
                problem?.Errors,
                problem?.Errors is null ? "La validation a échoué." : null
            );
        }

        if (response.StatusCode == HttpStatusCode.Conflict)
            return new LoanSubmissionResult(
                null,
                null,
                "Cet objet n'est pas disponible pour ces dates."
            );

        response.EnsureSuccessStatusCode();
        var loan = await response.Content.ReadFromJsonAsync<LoanResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Réponse de création du prêt vide.");
        return new LoanSubmissionResult(loan, null, null);
    }

    public async Task UpdateLoanStatusAsync(int id, LoanStatus status, CancellationToken ct)
    {
        using var message = await AuthorizedRequestAsync(
            HttpMethod.Patch,
            $"/api/staff/loans/{id}/status"
        );
        message.Content = JsonContent.Create(
            new UpdateLoanStatusRequest { Status = status },
            options: JsonOptions
        );
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task CreateEquipmentAsync(CreateEquipmentRequest request, CancellationToken ct)
    {
        using var message = await AuthorizedRequestAsync(HttpMethod.Post, "/api/staff/equipment");
        message.Content = JsonContent.Create(request, options: JsonOptions);
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateEquipmentAsync(
        int id,
        UpdateEquipmentRequest request,
        CancellationToken ct
    )
    {
        using var message = await AuthorizedRequestAsync(
            HttpMethod.Put,
            $"/api/staff/equipment/{id}"
        );
        message.Content = JsonContent.Create(request, options: JsonOptions);
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteEquipmentAsync(int id, CancellationToken ct)
    {
        using var message = await AuthorizedRequestAsync(
            HttpMethod.Delete,
            $"/api/staff/equipment/{id}"
        );
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task CreateLocationAsync(CreateLocationRequest request, CancellationToken ct)
    {
        using var message = await AuthorizedRequestAsync(HttpMethod.Post, "/api/staff/locations");
        message.Content = JsonContent.Create(request);
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateLocationAsync(
        int id,
        UpdateLocationRequest request,
        CancellationToken ct
    )
    {
        using var message = await AuthorizedRequestAsync(
            HttpMethod.Put,
            $"/api/staff/locations/{id}"
        );
        message.Content = JsonContent.Create(request);
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteLocationAsync(int id, CancellationToken ct)
    {
        using var message = await AuthorizedRequestAsync(
            HttpMethod.Delete,
            $"/api/staff/locations/{id}"
        );
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public Task<List<AccountResponse>> GetAccountsAsync(CancellationToken ct) =>
        GetAuthorizedAsync<List<AccountResponse>>(HttpMethod.Get, "/api/staff/accounts", null, ct);

    public async Task CreateAccountAsync(CreateAccountRequest request, CancellationToken ct)
    {
        using var message = await AuthorizedRequestAsync(HttpMethod.Post, "/api/staff/accounts");
        message.Content = JsonContent.Create(request, options: JsonOptions);
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateAccountAsync(
        string id,
        UpdateAccountRequest request,
        CancellationToken ct
    )
    {
        using var message = await AuthorizedRequestAsync(
            HttpMethod.Put,
            $"/api/staff/accounts/{Uri.EscapeDataString(id)}"
        );
        message.Content = JsonContent.Create(request, options: JsonOptions);
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteAccountAsync(string id, CancellationToken ct)
    {
        using var message = await AuthorizedRequestAsync(
            HttpMethod.Delete,
            $"/api/staff/accounts/{Uri.EscapeDataString(id)}"
        );
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task<T> GetAuthorizedAsync<T>(
        HttpMethod method,
        string uri,
        HttpContent? content,
        CancellationToken ct
    )
    {
        using var message = await AuthorizedRequestAsync(method, uri);
        message.Content = content;
        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Réponse API vide.");
    }

    private async Task<HttpRequestMessage> AuthorizedRequestAsync(HttpMethod method, string uri)
    {
        var context = contexts.HttpContext
            ?? throw new InvalidOperationException("Requête HTTP SSR absente.");
        var token = await context.GetTokenAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            "access_token"
        );
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Jeton absent sur une requête protégée.");

        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
}
