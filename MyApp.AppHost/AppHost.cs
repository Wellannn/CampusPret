var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddSqlServer("sql").WithDataVolume().AddDatabase("campuspret");

var keycloak = builder
    .AddKeycloak("keycloak", 8090)
    .WithDataVolume()
    .WithRealmImport(Path.Combine(builder.AppHostDirectory, "Keycloak"));

var api = builder
    .AddProject<Projects.CampusPret_ApiService>("apiservice")
    .WithReference(database)
    .WaitFor(database)
    .WaitFor(keycloak);

builder
    .AddProject<Projects.CampusPret_Web>("webfrontend", launchProfileName: "https")
    .WithReference(api)
    .WaitFor(api)
    .WaitFor(keycloak);

builder.Build().Run();
