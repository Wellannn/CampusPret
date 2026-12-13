[![GitHub Actions](https://github.com/Wellannn/CampusPret/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Wellannn/CampusPret/actions/workflows/ci.yml)
# CampusPrêt

**Auteurs : Satya DEJONGE et Simon PRUVOST**

CampusPrêt permet aux étudiants de consulter le matériel disponible et de
demander un prêt. Le personnel peut gérer les équipements, les lieux, les
demandes et les comptes.

## Prérequis

- Windows 10/11
- SDK .NET 10 : <https://dotnet.microsoft.com/download/dotnet/10.0>
- Docker Desktop, démarré avec les conteneurs Linux
- Aspire CLI : suivre le guide officiel pour Windows
  <https://aspire.dev/get-started/install-cli/>

Vérification de l'installation dans PowerShell :

```powershell
dotnet --version
aspire --version
docker info
```

## Démarrer l'application

Dans PowerShell, depuis la racine du dépôt :

```powershell
dotnet dev-certs https --trust
dotnet tool restore
dotnet run --project .\MyApp.AppHost\CampusPret.AppHost.csproj
```

Approuver le certificat HTTPS à l'invite. Aspire démarre SQL Server, Keycloak,
l'API et le site. L'URL du tableau de bord Aspire s'affiche dans le terminal.
Lors du premier démarrage, le site peut rester indisponible tant que son secret
Keycloak n'est pas configuré. Garder Aspire en cours d'exécution pendant les
étapes ci-dessous.

## Configuration initiale de Keycloak

1. Dans le tableau de bord Aspire, ouvrir la ressource `keycloak`, puis son
   endpoint **Admin Console**. Se connecter avec le compte administrateur
   bootstrap indiqué par cette ressource.
2. Sélectionner le realm `campus-pret`. L'import initial crée les clients et
   les comptes de démonstration `alice` et `bob`. Dans **Users**, ouvrir
   chaque compte et définir son mot de passe dans **Credentials**. Si le mot
   de passe est temporaire, son changement à la première connexion est normal.
3. Dans **Clients > campuspret-web > Credentials**, copier le secret du client.
4. Dans **Clients > campuspret-account-manager > Credentials**, copier
   également son secret. Dans **Service account roles > Assign role**,
   sélectionner le client `realm-management` et attribuer `manage-users`,
   `view-users`, `query-users` et `view-realm`.
5. Depuis la racine du dépôt, enregistrer les deux secrets localement.
   Remplacer les valeurs entre guillemets par les secrets correspondants.
   Ne pas ajouter ces secrets à Git :

```powershell
dotnet user-secrets set "Authentication:ClientSecret" "<SECRET_DU_CLIENT_WEB>" --project .\MyApp.Web\CampusPret.Web.csproj
dotnet user-secrets set "Keycloak:AdminClientSecret" "<SECRET_DU_CLIENT_DE_GESTION>" --project .\MyApp.ApiService\CampusPret.ApiService.csproj
```

Interrompre Aspire avec `Ctrl+C`, puis relancer la commande `dotnet run`
ci-dessus. Le site est accessible à <https://localhost:7240>. Les comptes
`alice` et `bob` sont des comptes de l'application, distincts du compte
administrateur utilisé pour la console Keycloak.

Keycloak garde ses comptes et réglages même après l'arrêt de l'application.
Au premier lancement, le fichier du dépôt initialise le realm `campus-pret`.
Si le realm a déjà été initialisé, modifier ce fichier puis redémarrer
l'application ne met pas Keycloak à jour. Les clients, les rôles et les secrets
doivent alors être modifiés directement dans la console Keycloak.

