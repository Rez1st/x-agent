using XAgent.Infrastructure;
using XAgent.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddXAgentOptions(builder.Configuration);
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
