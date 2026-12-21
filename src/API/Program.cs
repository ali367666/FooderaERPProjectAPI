using API.DependencyInjection;
using API.Extensions;
using Application.DependencyInjection;
using Infrastructure.DependencyInjection;

if (LicenseKeyPairCommand.TryRun(args))
    return;

var builder = LocalHosting.CreateBuilder(args);

builder.AddSerilogLogging();

builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddApiServices(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseApiPipeline();

app.Run();
