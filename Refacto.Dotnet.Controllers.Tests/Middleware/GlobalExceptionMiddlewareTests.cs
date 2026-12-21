using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Refacto.DotNet.Controllers.Middleware;
using Xunit;

namespace Refacto.Dotnet.Controllers.Tests.Middleware
{
    public class GlobalExceptionMiddlewareTests
    {
        private readonly CapturingLogger _logger = new();

        [Fact]
        public async Task Invoke_WhenNextSucceeds_LeavesResponseUntouched()
        {
            // Arrange
            DefaultHttpContext context = new();
            GlobalExceptionMiddleware sut = new(_ => Task.CompletedTask, _logger);

            // Act
            await sut.InvokeAsync(context);

            // Assert
            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
            Assert.Empty(_logger.Entries);
        }

        [Fact]
        public async Task Invoke_WhenNextThrows_LogsTheExceptionAsError()
        {
            // Arrange
            InvalidOperationException boom = new("boom");
            DefaultHttpContext context = new();
            GlobalExceptionMiddleware sut = new(_ => throw boom, _logger);

            // Act
            await sut.InvokeAsync(context);

            // Assert
            CapturingLogger.Entry entry = Assert.Single(_logger.Entries);
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.Same(boom, entry.Exception);
        }

        [Fact]
        public async Task Invoke_WhenNextThrows_Returns500ProblemJsonWithoutLeakingDetails()
        {
            // Arrange
            DefaultHttpContext context = new();
            context.Response.Body = new MemoryStream();
            GlobalExceptionMiddleware sut = new(_ => throw new InvalidOperationException("secret detail"), _logger);

            // Act
            await sut.InvokeAsync(context);

            // Assert
            Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
            Assert.StartsWith("application/problem+json", context.Response.ContentType);
            context.Response.Body.Position = 0;
            string body = await new StreamReader(context.Response.Body).ReadToEndAsync();
            Assert.DoesNotContain("secret detail", body);
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal(500, json.RootElement.GetProperty("status").GetInt32());
            Assert.True(json.RootElement.TryGetProperty("traceId", out _));
        }

        [Fact]
        public async Task Invoke_WhenResponseAlreadyStarted_RethrowsAfterLogging()
        {
            // Arrange
            DefaultHttpContext context = new();
            context.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpResponseFeature>(new StartedResponseFeature());
            GlobalExceptionMiddleware sut = new(_ => throw new InvalidOperationException("late"), _logger);

            // Act
            Task Act() => sut.InvokeAsync(context);

            // Assert
            _ = await Assert.ThrowsAsync<InvalidOperationException>(Act);
            _ = Assert.Single(_logger.Entries);
        }

        private sealed class StartedResponseFeature : Microsoft.AspNetCore.Http.Features.HttpResponseFeature
        {
            public override bool HasStarted => true;
        }

        private sealed class CapturingLogger : ILogger<GlobalExceptionMiddleware>
        {
            public record Entry(LogLevel Level, Exception? Exception, string Message);

            public List<Entry> Entries { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                Entries.Add(new Entry(logLevel, exception, formatter(state, exception)));
        }
    }
}
