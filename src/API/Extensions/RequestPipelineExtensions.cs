using API.Middlewares;
using Serilog;

namespace API.Extensions;

public static class RequestPipelineExtensions
{
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        // Behind a reverse proxy the real client address is read from its header; off until a proxy is configured.
        app.UseConfiguredForwardedHeaders();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseResponseCompression();
        app.UseMiddleware<ExceptionMiddleware>();
        app.UseMiddleware<CorrelationIdMiddleware>();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseSerilogRequestLogging();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHttpsRedirection();
        }

        app.UseCors(CorsExtensions.FrontendPolicy);
        app.UseLocalFiles();
        app.UseRateLimiter();
        app.UseAuthentication();
        // Cloud: a restaurant's server acting for one of the company's people.
        app.UseMiddleware<BranchActingUserMiddleware>();
        app.UseMiddleware<DeviceAccessMiddleware>();
        app.UseAuthorization();
        // Restaurant's server: what belongs to the cloud is changed there.
        app.UseMiddleware<CloudForwardingMiddleware>();
        app.MapControllers();
        app.MapHub<StoreHub>("/hubs/store");

        return app;
    }
}
