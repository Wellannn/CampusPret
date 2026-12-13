using CampusPret.Contracts;

namespace CampusPret.ApiService.Services;

public static class AccountSafetyPolicy
{
    public static bool MustProtectUpdate(
        AccountResponse account,
        string actorUsername,
        bool enabled,
        bool isAdmin,
        int activeAdminCount
    )
    {
        var isSelf = string.Equals(
            account.Username,
            actorUsername,
            StringComparison.OrdinalIgnoreCase
        );
        if (isSelf && (!enabled || (account.IsAdmin && !isAdmin)))
            return true;

        return account.Enabled
            && account.IsAdmin
            && (!enabled || !isAdmin)
            && activeAdminCount <= 1;
    }

    public static bool MustProtectDelete(
        AccountResponse account,
        string actorUsername,
        int activeAdminCount
    )
    {
        var isSelf = string.Equals(
            account.Username,
            actorUsername,
            StringComparison.OrdinalIgnoreCase
        );
        return isSelf || (account.Enabled && account.IsAdmin && activeAdminCount <= 1);
    }
}
