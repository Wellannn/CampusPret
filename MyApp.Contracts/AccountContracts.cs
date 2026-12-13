namespace CampusPret.Contracts;

/// <summary>Public profile and application roles for a Keycloak account.</summary>
public sealed record AccountResponse(
    string Id,
    string Username,
    string FirstName,
    string LastName,
    string Email,
    bool Enabled,
    bool IsAdmin
);

/// <summary>Payload for creating a user account with a temporary password.</summary>
public sealed record CreateAccountRequest
{
    /// <summary>The account's unique username.</summary>
    public required string Username { get; init; }

    /// <summary>The account holder's first name.</summary>
    public required string FirstName { get; init; }

    /// <summary>The account holder's last name.</summary>
    public required string LastName { get; init; }

    /// <summary>The account holder's email address.</summary>
    public required string Email { get; init; }

    /// <summary>The initial password, which Keycloak requires the user to change.</summary>
    public required string TemporaryPassword { get; init; }

    /// <summary>Whether the new account receives the admin role in addition to user.</summary>
    public bool IsAdmin { get; init; }
}

/// <summary>Payload for editing a user's profile, access and application role.</summary>
public sealed record UpdateAccountRequest
{
    /// <summary>The account holder's first name.</summary>
    public required string FirstName { get; init; }

    /// <summary>The account holder's last name.</summary>
    public required string LastName { get; init; }

    /// <summary>The account holder's email address.</summary>
    public required string Email { get; init; }

    /// <summary>Whether the account can sign in.</summary>
    public bool Enabled { get; init; }

    /// <summary>Whether the account has the admin role in addition to user.</summary>
    public bool IsAdmin { get; init; }
}
