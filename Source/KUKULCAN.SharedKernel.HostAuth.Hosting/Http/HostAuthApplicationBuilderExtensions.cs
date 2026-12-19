using Microsoft.AspNetCore.Builder;

namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Http;

/// <summary>Registers HostAuth HTTP error handling and correlation diagnostics.</summary>
public static class HostAuthApplicationBuilderExtensions
{
    /// <summary>
    /// Adds the HostAuth Problem Details and correlation middleware.
    /// Register this before endpoint execution and other middleware whose failures must be mapped.
    /// </summary>
    public static IApplicationBuilder UseHostAuthProblemDetails(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseMiddleware<HostAuthProblemDetailsMiddleware>();
        app.UseStatusCodePages(statusCodeContext =>
            HostAuthProblemDetailsMiddleware.WriteStatusCodeProblemDetailsAsync(statusCodeContext.HttpContext));
        return app;
    }
}
