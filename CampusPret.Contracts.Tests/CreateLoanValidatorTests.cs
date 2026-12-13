using CampusPret.Contracts;

namespace CampusPret.Contracts.Tests;

public sealed class CreateLoanValidatorTests
{
    private readonly CreateLoanValidator validator = new();

    [Fact]
    public async Task Refuse_une_periode_dont_la_fin_precede_le_debut()
    {
        var start = DateTimeOffset.UtcNow.Date.AddDays(3);
        var result = await validator.ValidateAsync(
            new CreateLoanRequest
            {
                EquipmentId = 1,
                StartsAt = start,
                EndsAt = start.AddDays(-1),
            }
        );

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(CreateLoanRequest.EndsAt)
        );
    }

    [Fact]
    public async Task Refuse_une_periode_superieure_a_trente_jours()
    {
        var start = DateTimeOffset.UtcNow.Date.AddDays(1);
        var result = await validator.ValidateAsync(
            new CreateLoanRequest
            {
                EquipmentId = 1,
                StartsAt = start,
                EndsAt = start.AddDays(31),
            }
        );

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(CreateLoanRequest.EndsAt)
        );
    }

    [Fact]
    public async Task Accepte_une_periode_valide_de_trente_jours_maximum()
    {
        var start = DateTimeOffset.UtcNow.Date.AddDays(1);
        var result = await validator.ValidateAsync(
            new CreateLoanRequest
            {
                EquipmentId = 1,
                StartsAt = start,
                EndsAt = start.AddDays(30),
            }
        );

        Assert.True(result.IsValid);
    }
}
