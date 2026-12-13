using CampusPret.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusPret.ApiService.Services;

public static class CampusPretSeeder
{
    public static async Task SeedAsync(CampusPretDbContext db, CancellationToken ct)
    {
        await db.Database.EnsureCreatedAsync(ct);
        if (await db.Equipment.AnyAsync(ct))
            return;

        var electronics = new Category { Name = "Électronique" };
        var audio = new Category { Name = "Audio et vidéo" };
        var laboratory = new Category { Name = "Laboratoire" };
        var library = new Location { Name = "Bibliothèque — accueil" };
        var fabLab = new Location { Name = "FabLab — salle B12" };
        db.AddRange(electronics, audio, laboratory, library, fabLab);
        db.Equipment.AddRange(
            new Equipment
            {
                Name = "Adaptateur USB-C multiport",
                Description = "Adaptateur HDMI, USB-A et lecteur de cartes pour les présentations.",
                Category = electronics,
                Location = library,
            },
            new Equipment
            {
                Name = "Calculatrice graphique",
                Description = "Calculatrice réinitialisée, avec câble USB.",
                Category = electronics,
                Location = library,
            },
            new Equipment
            {
                Name = "Microphone USB",
                Description = "Microphone de table pour les enregistrements et visioconférences.",
                Category = audio,
                Location = library,
            },
            new Equipment
            {
                Name = "Kit Arduino",
                Description = "Carte, câbles et capteurs pour les ateliers de prototypage.",
                Category = laboratory,
                Location = fabLab,
            },
            new Equipment
            {
                Name = "Webcam HD",
                Description = "Webcam USB avec support de moniteur.",
                Category = audio,
                Location = fabLab,
            }
        );
        await db.SaveChangesAsync(ct);
    }
}
