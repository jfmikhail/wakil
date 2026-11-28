var builder = DistributedApplication.CreateBuilder(args);

// Local dev: Postgres comes up in a container and the API gets its connection string.
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume();

var db = postgres.AddDatabase("wakil");

var api = builder.AddProject<Projects.Wakil_Api>("api")
    .WithReference(db)
    .WaitFor(db);

builder.Build().Run();
