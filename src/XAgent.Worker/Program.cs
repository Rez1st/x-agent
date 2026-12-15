using XAgent.Infrastructure;
using XAgent.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddXAgentOptions(builder.Configuration);
builder.Services.AddXAgentStorage(builder.Configuration);
builder.Services.AddOptions<OrchestratorOptions>()
    .Bind(builder.Configuration.GetSection(OrchestratorOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        orchestrator => orchestrator.RetryMaxDelay >= orchestrator.RetryBaseDelay,
        "Orchestrator:RetryMaxDelay must not be shorter than Orchestrator:RetryBaseDelay.")
    .ValidateOnStart();
builder.Services.AddXAgentOrchestration(builder.Configuration);
builder.Services.AddHostedService<OrchestratorLoop>();

var host = builder.Build();

// Local convenience only; in Azure migrations are a separate deploy step.
if (builder.Environment.IsDevelopment())
{
    await host.Services.MigrateXAgentDatabaseAsync();
}

await host.RunAsync();
