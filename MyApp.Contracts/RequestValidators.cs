using FluentValidation;

namespace CampusPret.Contracts;

/// <summary>Validates an equipment loan request.</summary>
public sealed class CreateLoanValidator : AbstractValidator<CreateLoanRequest>
{
    /// <summary>Creates the loan validation rules.</summary>
    public CreateLoanValidator()
    {
        RuleFor(request => request.EquipmentId).GreaterThan(0);

        RuleFor(request => request.StartsAt)
            .Must(startsAt => startsAt >= DateTimeOffset.UtcNow.Date)
            .WithMessage("La date de début doit être aujourd'hui ou plus tard.");

        RuleFor(request => request.EndsAt)
            .GreaterThan(request => request.StartsAt)
            .WithMessage("La date de fin doit être après la date de début.")
            .Must((request, endsAt) => endsAt <= request.StartsAt.AddDays(30))
            .WithMessage("Un prêt ne peut pas dépasser 30 jours.");
    }
}

/// <summary>Validates new catalog entries.</summary>
public sealed class CreateEquipmentValidator : AbstractValidator<CreateEquipmentRequest>
{
    /// <summary>Creates the equipment validation rules.</summary>
    public CreateEquipmentValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);

        RuleFor(request => request.Description).NotEmpty().MaximumLength(1000);

        RuleFor(request => request.CategoryId).GreaterThan(0);

        RuleFor(request => request.LocationId).GreaterThan(0);
    }
}

/// <summary>Validates catalog updates.</summary>
public sealed class UpdateEquipmentValidator : AbstractValidator<UpdateEquipmentRequest>
{
    /// <summary>Creates the equipment update validation rules.</summary>
    public UpdateEquipmentValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);

        RuleFor(request => request.Description).NotEmpty().MaximumLength(1000);

        RuleFor(request => request.CategoryId).GreaterThan(0);

        RuleFor(request => request.LocationId).GreaterThan(0);
    }
}

/// <summary>Validates new pickup locations.</summary>
public sealed class CreateLocationValidator : AbstractValidator<CreateLocationRequest>
{
    /// <summary>Creates the location validation rules.</summary>
    public CreateLocationValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
    }
}

/// <summary>Validates pickup location updates.</summary>
public sealed class UpdateLocationValidator : AbstractValidator<UpdateLocationRequest>
{
    /// <summary>Creates the location update validation rules.</summary>
    public UpdateLocationValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
    }
}

/// <summary>Validates newly created Keycloak accounts.</summary>
public sealed class CreateAccountValidator : AbstractValidator<CreateAccountRequest>
{
    /// <summary>Creates the account creation rules.</summary>
    public CreateAccountValidator()
    {
        RuleFor(request => request.Username).NotEmpty().MaximumLength(100);
        RuleFor(request => request.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.LastName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(request => request.TemporaryPassword)
            .NotEmpty()
            .MinimumLength(12)
            .MaximumLength(128);
    }
}

/// <summary>Validates account profile and access updates.</summary>
public sealed class UpdateAccountValidator : AbstractValidator<UpdateAccountRequest>
{
    /// <summary>Creates the account update rules.</summary>
    public UpdateAccountValidator()
    {
        RuleFor(request => request.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.LastName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(320);
    }
}
