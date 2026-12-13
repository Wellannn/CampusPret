using CampusPret.ApiService.Services;
using CampusPret.Contracts;

namespace CampusPret.Contracts.Tests;

public sealed class AccountSafetyPolicyTests
{
    private static readonly AccountResponse Admin = new(
        "keycloak-user-id",
        "bob",
        "Bob",
        "Etudiant",
        "bob@example.test",
        Enabled: true,
        IsAdmin: true
    );

    [Fact]
    public void Empeche_un_admin_de_retirer_ses_propres_droits()
    {
        Assert.True(AccountSafetyPolicy.MustProtectUpdate(Admin, "bob", true, false, 2));
        Assert.True(AccountSafetyPolicy.MustProtectUpdate(Admin, "bob", false, true, 2));
        Assert.False(AccountSafetyPolicy.MustProtectUpdate(Admin, "bob", true, true, 2));
    }

    [Fact]
    public void Empeche_la_desactivation_ou_suppression_du_dernier_admin_actif()
    {
        Assert.True(AccountSafetyPolicy.MustProtectUpdate(Admin, "alice", false, true, 1));
        Assert.True(AccountSafetyPolicy.MustProtectUpdate(Admin, "alice", true, false, 1));
        Assert.True(AccountSafetyPolicy.MustProtectDelete(Admin, "alice", 1));
    }

    [Fact]
    public void Autorise_le_retrait_d_un_admin_s_il_en_reste_un_autre_actif()
    {
        Assert.False(AccountSafetyPolicy.MustProtectUpdate(Admin, "alice", false, true, 2));
        Assert.False(AccountSafetyPolicy.MustProtectUpdate(Admin, "alice", true, false, 2));
        Assert.False(AccountSafetyPolicy.MustProtectDelete(Admin, "alice", 2));
    }
}
