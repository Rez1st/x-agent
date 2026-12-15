using System.Text.Json.Serialization;
using XAgent.Api.Endpoints;
using XAgent.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddXAgentStorage(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Local convenience only, like the Worker; in Azure migrations are a separate deploy step.
    await app.Services.MigrateXAgentDatabaseAsync();
}
else
{
    // Locally the page reaches the Api through the Vite proxy over http; a redirect would break it.
    app.UseHttpsRedirection();
}


app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithName("Health");

app.MapAgentEndpoints();
app.MapPostEndpoints();

await app.RunAsync();

// Lets the Api tests start the app with WebApplicationFactory.
public partial class Program;
