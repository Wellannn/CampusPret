using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusPret.Contracts;

namespace CampusPret.ApiService.Services;

public sealed class KeycloakAccountManagementService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<KeycloakAccountManagementService> logger
) : IAccountManagementService
{
    private const string HttpClientName = "KeycloakAdmin";
    private const int UserPageSize = 100;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim mutationLock = new(1, 1);
    private readonly SemaphoreSlim tokenLock = new(1, 1);
    private string? cachedToken;
    private DateTimeOffset tokenExpiresAt;

    private string AdminClientId =>
        configuration["Keycloak:AdminClientId"] ?? "campuspret-account-manager";

    public async Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(CancellationToken ct)
    {
        var accounts = new List<AccountResponse>();
        for (var first = 0; ; first += UserPageSize)
        {
            using var response = await SendAdminAsync(
                HttpMethod.Get,
                $"users?first={first}&max={UserPageSize}",
                null,
                ct
            );
            response.EnsureSuccessStatusCode();
            var users = await response.Content.ReadFromJsonAsync<List<KeycloakUser>>(
                JsonOptions,
                ct
            ) ?? throw new InvalidOperationException("Keycloak returned an empty user list.");

            foreach (var user in users)
            {
                if (!IsManagedAccount(user))
                    continue;

                var account = await ToAccountResponseAsync(user, ct);
                accounts.Add(account);
            }

            if (users.Count < UserPageSize)
                break;
        }

        return accounts.OrderBy(account => account.Username).ToList();
    }

    public async Task<AccountResponse?> GetAccountAsync(string id, CancellationToken ct)
    {
        var user = await GetUserAsync(id, ct);
        return user is null || !IsManagedAccount(user)
            ? null
            : await ToAccountResponseAsync(user, ct);
    }

    public async Task<AccountOperationResult<AccountResponse>> CreateAccountAsync(
        CreateAccountRequest request,
        CancellationToken ct
    )
    {
        await mutationLock.WaitAsync(ct);
        try
        {
            var newUser = new KeycloakUser
            {
                Username = request.Username.Trim(),
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = request.Email.Trim(),
                EmailVerified = false,
                Enabled = false,
            };

            using var response = await SendAdminAsync(
                HttpMethod.Post,
                "users",
                JsonContent.Create(newUser, options: JsonOptions),
                ct
            );
            if (response.StatusCode == HttpStatusCode.Conflict)
                return new(AccountOperationStatus.Conflict, null);

            response.EnsureSuccessStatusCode();
            var id = GetCreatedUserId(response);
            try
            {
                await AddRolesAsync(id, request.IsAdmin, ct);
                await SetTemporaryPasswordAsync(id, request.TemporaryPassword, ct);

                var enabledUser = newUser with { Id = id, Enabled = true };
                using var enableResponse = await SendAdminAsync(
                    HttpMethod.Put,
                    $"users/{Escape(id)}",
                    JsonContent.Create(enabledUser, options: JsonOptions),
                    ct
                );
                enableResponse.EnsureSuccessStatusCode();

                var account = await GetAccountAsync(id, ct)
                    ?? throw new InvalidOperationException(
                        "Keycloak created an account that could not be retrieved."
                    );
                return new(AccountOperationStatus.Success, account);
            }
            catch (Exception exception)
                when (exception
                        is HttpRequestException
                            or InvalidOperationException
                            or JsonException
                            or OperationCanceledException
                )
            {
                await DeleteIncompleteAccountAsync(id);
                throw;
            }
        }
        finally
        {
            mutationLock.Release();
        }
    }

    public async Task<AccountOperationResult<AccountResponse>> UpdateAccountAsync(
        string id,
        UpdateAccountRequest request,
        string actorUsername,
        CancellationToken ct
    )
    {
        await mutationLock.WaitAsync(ct);
        try
        {
            var currentUser = await GetUserAsync(id, ct);
            if (currentUser is null || !IsManagedAccount(currentUser))
                return new(AccountOperationStatus.NotFound, null);

            var current = await ToAccountResponseAsync(currentUser, ct);
            var accounts = await GetAccountsAsync(ct);
            var activeAdminCount = accounts.Count(account => account.Enabled && account.IsAdmin);
            if (
                AccountSafetyPolicy.MustProtectUpdate(
                    current,
                    actorUsername,
                    request.Enabled,
                    request.IsAdmin,
                    activeAdminCount
                )
            )
                return new(AccountOperationStatus.Protected, null);

            var updatedUser = currentUser with
            {
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = request.Email.Trim(),
                EmailVerified =
                    string.Equals(
                        currentUser.Email,
                        request.Email.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    ) && currentUser.EmailVerified,
                Enabled = request.Enabled,
            };
            using var response = await SendAdminAsync(
                HttpMethod.Put,
                $"users/{Escape(id)}",
                JsonContent.Create(updatedUser, options: JsonOptions),
                ct
            );
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new(AccountOperationStatus.NotFound, null);
            if (response.StatusCode == HttpStatusCode.Conflict)
                return new(AccountOperationStatus.Conflict, null);
            response.EnsureSuccessStatusCode();

            await UpdateRolesAsync(id, current.IsAdmin, request.IsAdmin, ct);
            var updated = await GetAccountAsync(id, ct)
                ?? throw new InvalidOperationException(
                    "Keycloak updated an account that could not be retrieved."
                );
            return new(AccountOperationStatus.Success, updated);
        }
        finally
        {
            mutationLock.Release();
        }
    }

    public async Task<AccountOperationStatus> DeleteAccountAsync(
        string id,
        string actorUsername,
        CancellationToken ct
    )
    {
        await mutationLock.WaitAsync(ct);
        try
        {
            var user = await GetUserAsync(id, ct);
            if (user is null || !IsManagedAccount(user))
                return AccountOperationStatus.NotFound;

            var account = await ToAccountResponseAsync(user, ct);
            var accounts = await GetAccountsAsync(ct);
            var activeAdminCount = accounts.Count(item => item.Enabled && item.IsAdmin);
            if (AccountSafetyPolicy.MustProtectDelete(account, actorUsername, activeAdminCount))
                return AccountOperationStatus.Protected;

            using var response = await SendAdminAsync(
                HttpMethod.Delete,
                $"users/{Escape(id)}",
                null,
                ct
            );
            if (response.StatusCode == HttpStatusCode.NotFound)
                return AccountOperationStatus.NotFound;
            response.EnsureSuccessStatusCode();
            logger.LogInformation("Deleted managed account {AccountId}.", id);
            return AccountOperationStatus.Success;
        }
        finally
        {
            mutationLock.Release();
        }
    }

    private async Task<AccountResponse> ToAccountResponseAsync(
        KeycloakUser user,
        CancellationToken ct
    )
    {
        var id = user.Id
            ?? throw new InvalidOperationException("Keycloak returned a user without an ID.");
        var roles = await GetRealmRolesAsync(id, ct);
        return new AccountResponse(
            id,
            user.Username ?? "",
            user.FirstName ?? "",
            user.LastName ?? "",
            user.Email ?? "",
            user.Enabled,
            roles.Any(role => role.Name == "admin")
        );
    }

    private async Task<KeycloakUser?> GetUserAsync(string id, CancellationToken ct)
    {
        using var response = await SendAdminAsync(HttpMethod.Get, $"users/{Escape(id)}", null, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<KeycloakUser>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Keycloak returned an empty user.");
    }

    private async Task<List<KeycloakRole>> GetRealmRolesAsync(string id, CancellationToken ct)
    {
        using var response = await SendAdminAsync(
            HttpMethod.Get,
            $"users/{Escape(id)}/role-mappings/realm",
            null,
            ct
        );
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<KeycloakRole>>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Keycloak returned an empty role list.");
    }

    private async Task AddRolesAsync(string id, bool isAdmin, CancellationToken ct)
    {
        var userRole = await GetRealmRoleAsync("user", ct);
        var roles = new List<KeycloakRole> { userRole };
        if (isAdmin)
            roles.Add(await GetRealmRoleAsync("admin", ct));

        using var response = await SendAdminAsync(
            HttpMethod.Post,
            $"users/{Escape(id)}/role-mappings/realm",
            JsonContent.Create(roles, options: JsonOptions),
            ct
        );
        response.EnsureSuccessStatusCode();
    }

    private async Task UpdateRolesAsync(
        string id,
        bool wasAdmin,
        bool shouldBeAdmin,
        CancellationToken ct
    )
    {
        var roles = await GetRealmRolesAsync(id, ct);
        if (!roles.Any(role => role.Name == "user"))
            await AddRolesAsync(id, false, ct);

        if (wasAdmin == shouldBeAdmin)
            return;

        var adminRole = await GetRealmRoleAsync("admin", ct);
        using var response = await SendAdminAsync(
            shouldBeAdmin ? HttpMethod.Post : HttpMethod.Delete,
            $"users/{Escape(id)}/role-mappings/realm",
            JsonContent.Create(new[] { adminRole }, options: JsonOptions),
            ct
        );
        response.EnsureSuccessStatusCode();
    }

    private async Task<KeycloakRole> GetRealmRoleAsync(string roleName, CancellationToken ct)
    {
        using var response = await SendAdminAsync(
            HttpMethod.Get,
            $"roles/{Escape(roleName)}",
            null,
            ct
        );
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<KeycloakRole>(JsonOptions, ct)
            ?? throw new InvalidOperationException($"Keycloak role '{roleName}' was empty.");
    }

    private async Task SetTemporaryPasswordAsync(string id, string password, CancellationToken ct)
    {
        using var response = await SendAdminAsync(
            HttpMethod.Put,
            $"users/{Escape(id)}/reset-password",
            JsonContent.Create(
                new KeycloakCredential("password", password, Temporary: true),
                options: JsonOptions
            ),
            ct
        );
        response.EnsureSuccessStatusCode();
    }

    private async Task DeleteIncompleteAccountAsync(string id)
    {
        try
        {
            using var response = await SendAdminAsync(
                HttpMethod.Delete,
                $"users/{Escape(id)}",
                null,
                CancellationToken.None
            );
            if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.NotFound)
                logger.LogError(
                    "Keycloak returned {StatusCode} while cleaning up incomplete account {AccountId}.",
                    response.StatusCode,
                    id
                );
        }
        catch (Exception exception)
            when (exception
                    is HttpRequestException
                        or InvalidOperationException
                        or OperationCanceledException
            )
        {
            logger.LogError(exception, "Could not clean up incomplete account {AccountId}.", id);
        }
    }

    private async Task<HttpResponseMessage> SendAdminAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        CancellationToken ct
    )
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(method, $"{GetAdminBaseUrl()}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await GetAdminTokenAsync(ct)
        );
        request.Content = content;
        return await client.SendAsync(request, ct);
    }

    private async Task<string> GetAdminTokenAsync(CancellationToken ct)
    {
        if (cachedToken is not null && tokenExpiresAt > DateTimeOffset.UtcNow.AddSeconds(30))
            return cachedToken;

        await tokenLock.WaitAsync(ct);
        try
        {
            if (cachedToken is not null && tokenExpiresAt > DateTimeOffset.UtcNow.AddSeconds(30))
                return cachedToken;

            var authority = GetAuthority();
            var secret = configuration["Keycloak:AdminClientSecret"];
            if (string.IsNullOrWhiteSpace(secret))
                throw new InvalidOperationException(
                    "Keycloak:AdminClientSecret is not configured for account management."
                );

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"{authority}/protocol/openid-connect/token"
            )
            {
                Content = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "client_credentials",
                        ["client_id"] = AdminClientId,
                        ["client_secret"] = secret,
                    }
                ),
            };
            using var response = await httpClientFactory
                .CreateClient(HttpClientName)
                .SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            var token = await response.Content.ReadFromJsonAsync<KeycloakToken>(JsonOptions, ct)
                ?? throw new InvalidOperationException("Keycloak returned an empty access token.");
            cachedToken = token.AccessToken;
            tokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn);
            return cachedToken;
        }
        finally
        {
            tokenLock.Release();
        }
    }

    private string GetAuthority()
    {
        var authority = configuration["Authentication:Authority"]
            ?? throw new InvalidOperationException("Authentication:Authority is not configured.");
        return authority.TrimEnd('/');
    }

    private string GetAdminBaseUrl()
    {
        var authority = new Uri(GetAuthority(), UriKind.Absolute);
        var realmPath = authority.AbsolutePath.TrimEnd('/');
        const string realmSegment = "/realms/";
        var realmIndex = realmPath.IndexOf(realmSegment, StringComparison.Ordinal);
        if (realmIndex < 0)
            throw new InvalidOperationException(
                "Authentication:Authority must include the Keycloak realm path."
            );

        var adminPath = realmPath[..realmIndex] + "/admin" + realmPath[realmIndex..];
        return authority.GetLeftPart(UriPartial.Authority) + adminPath;
    }

    private bool IsManagedAccount(KeycloakUser user) =>
        user.ServiceAccountClientId is null
        && !(
            user.Username?.StartsWith("service-account-", StringComparison.OrdinalIgnoreCase)
            ?? false
        );

    private static string GetCreatedUserId(HttpResponseMessage response)
    {
        var location = response.Headers.Location?.ToString();
        var id = location?.TrimEnd('/').Split('/').LastOrDefault();
        return string.IsNullOrWhiteSpace(id)
            ? throw new InvalidOperationException(
                "Keycloak created a user without returning its resource location."
            )
            : Uri.UnescapeDataString(id);
    }

    private static string Escape(string value) => Uri.EscapeDataString(value);

    private sealed record KeycloakUser
    {
        public KeycloakUser() { }

        public string? Id { get; init; }
        public string? Username { get; init; }
        public string? FirstName { get; init; }
        public string? LastName { get; init; }
        public string? Email { get; init; }
        public bool EmailVerified { get; init; }
        public bool Enabled { get; init; }
        public string? ServiceAccountClientId { get; init; }
    }

    private sealed record KeycloakRole
    {
        public KeycloakRole() { }

        public string? Id { get; init; }
        public string? Name { get; init; }
    }

    private sealed record KeycloakCredential(string Type, string Value, bool Temporary);

    private sealed record KeycloakToken
    {
        public KeycloakToken() { }

        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = "";

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }
    }
}
