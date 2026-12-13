namespace CampusPret.E2E;

public sealed class CampusPretPlaywrightFactAttribute : FactAttribute
{
    public CampusPretPlaywrightFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CAMPUSPRET_BASE_URL")))
            Skip = "Définir CAMPUSPRET_BASE_URL après avoir lancé Aspire pour exécuter ce test.";
    }
}
