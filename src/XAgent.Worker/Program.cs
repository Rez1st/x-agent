using XAgent.Infrastructure;
using XAgent.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddXAgentOptions(builder.Configuration);
builder.Services.AddXAgentStorage(builder.Configuration);
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

// Local convenience only; in Azure migrations are a separate deploy step.
if (builder.Environment.IsDevelopment())
{
    await host.Services.MigrateXAgentDatabaseAsync();
}

await host.RunAsync();
