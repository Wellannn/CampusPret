using CampusPret.Contracts;

namespace CampusPret.Contracts.Tests;

public sealed class AccountValidatorTests
{
    [Fact]
    public async Task Refuse_un_mot_de_passe_temporaire_trop_court()
    {
        var result = await new CreateAccountValidator().ValidateAsync(
            ValidRequest() with
            {
                TemporaryPassword = "short",
            }
        );

        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(CreateAccountRequest.TemporaryPassword)
        );
    }

    [Fact]
    public async Task Accepte_un_compte_valide_avec_un_mot_de_passe_temporaire()
    {
        var result = await new CreateAccountValidator().ValidateAsync(ValidRequest());

        Assert.True(result.IsValid);
    }

    private static CreateAccountRequest ValidRequest() =>
        new()
        {
            Username = "nouvel-etudiant",
            FirstName = "Nouveau",
            LastName = "Étudiant",
            Email = "nouvel-etudiant@example.test",
            TemporaryPassword = "MotDePasseTemporaire123!",
        };
}
