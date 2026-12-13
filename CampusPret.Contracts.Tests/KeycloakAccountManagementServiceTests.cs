using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CampusPret.ApiService.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusPret.Contracts.Tests;

public sealed class KeycloakAccountManagementServiceTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Authentication:Authority"] = "https://localhost:8090/realms/campus-pret",
                ["Keycloak:AdminClientSecret"] = "test-secret",
            }
        )
        .Build();

    [Fact]
    public async Task Utilise_le_jeton_client_credentials_pour_les_requetes_admin()
    {
        var handler = new KeycloakHandler();
        var service = CreateService(handler);

        await service.GetAccountsAsync(CancellationToken.None);
        await service.GetAccountsAsync(CancellationToken.None);

        Assert.Equal(1, handler.TokenRequestCount);
        Assert.Equal(2, handler.AdminRequestCount);
        Assert.All(handler.AdminAuthorizationHeaders, header =>
            Assert.Equal("Bearer", header?.Scheme)
        );
        Assert.All(handler.AdminAuthorizationHeaders, header =>
            Assert.Equal("test-access-token", header?.Parameter)
        );
    }

    [Fact]
    public async Task Supprime_le_compte_incomplet_si_l_attribution_des_roles_echoue()
    {
        var handler = new KeycloakHandler { RejectRealmRoleLookup = true };
        var service = CreateService(handler);
        var request = new CreateAccountRequest
        {
            Username = "new-student",
            FirstName = "New",
            LastName = "Student",
            Email = "new-student@example.test",
            TemporaryPassword = "A-valid-temporary-password-1!",
        };

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.CreateAccountAsync(request, CancellationToken.None)
        );

        Assert.Equal(1, handler.UserCreationCount);
        Assert.Equal(1, handler.IncompleteAccountDeleteCount);
    }

    private static KeycloakAccountManagementService CreateService(KeycloakHandler handler) =>
        new(
            new KeycloakHttpClientFactory(handler),
            Configuration,
            NullLogger<KeycloakAccountManagementService>.Instance
        );

    private sealed class KeycloakHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class KeycloakHandler : HttpMessageHandler
    {
        public int TokenRequestCount { get; private set; }
        public int AdminRequestCount { get; private set; }
        public int UserCreationCount { get; private set; }
        public int IncompleteAccountDeleteCount { get; private set; }
        public bool RejectRealmRoleLookup { get; init; }
        public List<AuthenticationHeaderValue?> AdminAuthorizationHeaders { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/protocol/openid-connect/token") == true)
            {
                TokenRequestCount++;
                return Task.FromResult(
                    JsonResponse("""{"access_token":"test-access-token","expires_in":300}""")
                );
            }

            if (request.RequestUri?.AbsolutePath == "/admin/realms/campus-pret/users")
            {
                if (request.Method == HttpMethod.Post)
                {
                    UserCreationCount++;
                    return Task.FromResult(
                        new HttpResponseMessage(HttpStatusCode.Created)
                        {
                            Headers =
                            {
                                Location = new Uri(
                                    "https://localhost:8090/admin/realms/campus-pret/users/partial-id"
                                ),
                            },
                        }
                    );
                }

                AdminRequestCount++;
                AdminAuthorizationHeaders.Add(request.Headers.Authorization);
                return Task.FromResult(JsonResponse("[]"));
            }

            if (
                RejectRealmRoleLookup
                && request.RequestUri?.AbsolutePath == "/admin/realms/campus-pret/roles/user"
            )
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));

            if (
                request.Method == HttpMethod.Delete
                && request.RequestUri?.AbsolutePath == "/admin/realms/campus-pret/users/partial-id"
            )
            {
                IncompleteAccountDeleteCount++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static HttpResponseMessage JsonResponse(string json) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
    }
}
