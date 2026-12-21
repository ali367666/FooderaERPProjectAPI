using Microsoft.Extensions.FileProviders;

namespace API.Extensions;

public static class LocalFilesExtensions
{
    /// <summary>
    /// Serves the uploaded files when they are kept on this computer's disk ("Files:LocalPath"), at the same
    /// "/{bucket}/{name}" address they have in MinIO. Without that setting nothing is added.
    /// </summary>
    public static WebApplication UseLocalFiles(this WebApplication app)
    {
        var root = app.Configuration["Files:LocalPath"];
        if (string.IsNullOrWhiteSpace(root))
            return app;

        var bucket = app.Configuration["Minio:Bucket"]!;
        var folder = Path.GetFullPath(Path.Combine(root, bucket));
        Directory.CreateDirectory(folder);

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            RequestPath = $"/{bucket}",
            OnPrepareResponse = context =>
            {
                // Uploads include SVG, which can carry script: opened directly it must run nothing.
                context.Context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                context.Context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
            }
        });

        return app;
    }
}
