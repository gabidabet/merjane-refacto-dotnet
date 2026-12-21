using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Refacto.DotNet.Controllers.Middleware
{
    /// <summary>
    /// Last-resort handler: logs any unhandled exception and answers with a generic
    /// 500 problem+json that never exposes exception details to the caller.
    /// </summary>
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                string traceId = Activity.Current?.Id ?? context.TraceIdentifier;
                _logger.LogError(ex, "Unhandled exception while processing {Method} {Path} (trace {TraceId})",
                    context.Request.Method, context.Request.Path, traceId);

                if (context.Response.HasStarted)
                {
                    throw;
                }

                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                ProblemDetails problem = new()
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "An unexpected error occurred.",
                    Extensions = { ["traceId"] = traceId },
                };
                await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
            }
        }
    }
}
