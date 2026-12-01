var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("app");

// Migrations finish before the Api and the Worker start, so replicas never race to migrate.
var migrator = builder.AddDotnetProject("migrator", "../Migrator/Migrator.csproj")
    .WithReference(db)
    .WaitFor(db);

builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithReference(db)
    .WaitForCompletion(migrator);

builder.AddDotnetProject("worker", "../Worker/Worker.csproj")
    .WithReference(db)
    .WaitForCompletion(migrator);

await builder.Build().RunAsync();
