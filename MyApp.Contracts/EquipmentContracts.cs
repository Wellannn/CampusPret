namespace CampusPret.Contracts;

/// <summary>Public information about an equipment item.</summary>
public sealed record EquipmentResponse(
    int Id,
    string Name,
    string Description,
    string Category,
    string Location,
    bool IsAvailable
)
{
    /// <summary>The category identifier used when editing the item.</summary>
    public int CategoryId { get; init; }

    /// <summary>The pickup location identifier used when editing the item.</summary>
    public int LocationId { get; init; }
}

/// <summary>A category that can be used to filter the public catalog.</summary>
public sealed record CategoryResponse(int Id, string Name);

/// <summary>A pickup point for equipment loans.</summary>
public sealed record LocationResponse(int Id, string Name);

/// <summary>Payload for adding a pickup location.</summary>
public sealed record CreateLocationRequest
{
    /// <summary>The display name of the pickup location.</summary>
    public required string Name { get; init; }
}

/// <summary>Payload for renaming a pickup location.</summary>
public sealed record UpdateLocationRequest
{
    /// <summary>The new display name of the pickup location.</summary>
    public required string Name { get; init; }
}

/// <summary>Payload for adding equipment to the catalog.</summary>
public sealed record CreateEquipmentRequest
{
    /// <summary>The display name of the item.</summary>
    public required string Name { get; init; }

    /// <summary>A short description of the item and its contents.</summary>
    public required string Description { get; init; }

    /// <summary>The existing category identifier.</summary>
    public required int CategoryId { get; init; }

    /// <summary>The existing pickup location identifier.</summary>
    public required int LocationId { get; init; }
}

/// <summary>Payload for changing an equipment item's catalog details.</summary>
public sealed record UpdateEquipmentRequest
{
    /// <summary>The display name of the item.</summary>
    public required string Name { get; init; }

    /// <summary>A short description of the item and its contents.</summary>
    public required string Description { get; init; }

    /// <summary>The existing category identifier.</summary>
    public required int CategoryId { get; init; }

    /// <summary>The existing pickup location identifier.</summary>
    public required int LocationId { get; init; }
}

/// <summary>Information needed to request an equipment loan.</summary>
public sealed record CreateLoanRequest
{
    /// <summary>The identifier of the requested equipment.</summary>
    public required int EquipmentId { get; init; }

    /// <summary>The requested start time, including its UTC offset.</summary>
    public required DateTimeOffset StartsAt { get; init; }

    /// <summary>The requested end time, including its UTC offset.</summary>
    public required DateTimeOffset EndsAt { get; init; }
}

/// <summary>The lifecycle state of a loan request.</summary>
public enum LoanStatus
{
    /// <summary>The request is awaiting a staff decision.</summary>
    Pending,

    /// <summary>The request is accepted.</summary>
    Approved,

    /// <summary>The request is declined.</summary>
    Declined,

    /// <summary>The borrowed item has been returned.</summary>
    Returned,
}

/// <summary>A loan request returned by the API.</summary>
public sealed record LoanResponse(
    int Id,
    int EquipmentId,
    string EquipmentName,
    string Borrower,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    LoanStatus Status
);

/// <summary>Payload for a staff member's decision on a loan.</summary>
public sealed record UpdateLoanStatusRequest
{
    /// <summary>The new status requested by staff.</summary>
    public required LoanStatus Status { get; init; }
}

/// <summary>Validation errors returned by the API.</summary>
public sealed record ValidationProblemResponse(Dictionary<string, string[]> Errors);
