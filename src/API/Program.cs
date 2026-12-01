using API.DependencyInjection;
using API.Extensions;
using Application.DependencyInjection;
using Infrastructure.DependencyInjection;
using Infrastructure.Extensions;

if (LicenseKeyPairCommand.TryRun(args))
    return;

var builder = WebApplication.CreateBuilder(args);

builder.AddSerilogLogging();

builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddApiServices(builder.Configuration, builder.Environment);

var app = builder.Build();

await app.SeedIdentityAsync();

app.UseApiPipeline();

app.Run();
