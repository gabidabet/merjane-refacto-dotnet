using System.Diagnostics;

namespace Refacto.DotNet.Controllers.Middleware
{
    /// <summary>
    /// Logs the start and the end of every HTTP request: method, path, status code and duration.
    /// Registered first so it also sees the 500 written by <see cref="GlobalExceptionMiddleware"/>.
    /// </summary>
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;
        private readonly TimeSpan _slowThreshold;

        /// <summary>Requests slower than this are logged as Warning so they survive the volume filter.</summary>
        public static readonly TimeSpan DefaultSlowThreshold = TimeSpan.FromMilliseconds(500);

        public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger, TimeSpan? slowThreshold = null)
        {
            _next = next;
            _logger = logger;
            _slowThreshold = slowThreshold ?? DefaultSlowThreshold;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            long started = Stopwatch.GetTimestamp();
            _logger.LogInformation("HTTP {Method} {Path} started", context.Request.Method, context.Request.Path);
            try
            {
                await _next(context);
            }
            finally
            {
                int status = context.Response.StatusCode;
                TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
                LogLevel level = status >= 500 ? LogLevel.Error
                    : status >= 400 || elapsed >= _slowThreshold ? LogLevel.Warning
                    : LogLevel.Information;
                _logger.Log(level, "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs} ms",
                    context.Request.Method, context.Request.Path, status, elapsed.TotalMilliseconds);
            }
        }
    }
}
