using XAgent.Infrastructure;
using XAgent.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddXAgentOptions(builder.Configuration);
builder.Services.AddXAgentStorage(builder.Configuration);
builder.Services.AddOptions<OrchestratorOptions>()
    .Bind(builder.Configuration.GetSection(OrchestratorOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<OrchestratorLoop>();

var host = builder.Build();

// Local convenience only; in Azure migrations are a separate deploy step.
if (builder.Environment.IsDevelopment())
{
    await host.Services.MigrateXAgentDatabaseAsync();
}

await host.RunAsync();
