using CampusPret.Contracts;

namespace CampusPret.ApiService.Services;

public interface IAccountManagementService
{
    Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(CancellationToken ct);
    Task<AccountResponse?> GetAccountAsync(string id, CancellationToken ct);
    Task<AccountOperationResult<AccountResponse>> CreateAccountAsync(
        CreateAccountRequest request,
        CancellationToken ct
    );
    Task<AccountOperationResult<AccountResponse>> UpdateAccountAsync(
        string id,
        UpdateAccountRequest request,
        string actorUsername,
        CancellationToken ct
    );
    Task<AccountOperationStatus> DeleteAccountAsync(
        string id,
        string actorUsername,
        CancellationToken ct
    );
}

public enum AccountOperationStatus
{
    Success,
    NotFound,
    Conflict,
    Protected,
}

public sealed record AccountOperationResult<T>(AccountOperationStatus Status, T? Value);
