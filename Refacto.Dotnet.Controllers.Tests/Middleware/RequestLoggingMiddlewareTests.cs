using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Refacto.DotNet.Controllers.Middleware;
using Xunit;

namespace Refacto.Dotnet.Controllers.Tests.Middleware
{
    public class RequestLoggingMiddlewareTests
    {
        private readonly CapturingLogger _logger = new();

        private static DefaultHttpContext ContextFor(string method, string path)
        {
            DefaultHttpContext context = new();
            context.Request.Method = method;
            context.Request.Path = path;
            return context;
        }

        [Fact]
        public async Task Invoke_LogsStartAndEndWithMethodPathStatusAndDuration()
        {
            // Arrange
            DefaultHttpContext context = ContextFor("POST", "/orders/1/processOrder");
            RequestLoggingMiddleware sut = new(_ => Task.CompletedTask, _logger);

            // Act
            await sut.InvokeAsync(context);

            // Assert
            Assert.Equal(2, _logger.Entries.Count);
            Assert.All(_logger.Entries, entry => Assert.Equal(LogLevel.Information, entry.Level));
            Assert.Equal("HTTP POST /orders/1/processOrder started", _logger.Entries[0].Message);
            Assert.StartsWith("HTTP POST /orders/1/processOrder responded 200 in ", _logger.Entries[1].Message);
            Assert.EndsWith(" ms", _logger.Entries[1].Message);
        }

        [Theory]
        [InlineData(404, LogLevel.Warning)]
        [InlineData(500, LogLevel.Error)]
        public async Task Invoke_LogsTheEndAtALevelMatchingTheStatusCode(int status, LogLevel expected)
        {
            // Arrange
            DefaultHttpContext context = ContextFor("GET", "/x");
            RequestLoggingMiddleware sut = new(context => { context.Response.StatusCode = status; return Task.CompletedTask; }, _logger);

            // Act
            await sut.InvokeAsync(context);

            // Assert
            Assert.Equal(expected, _logger.Entries[^1].Level);
            Assert.Contains($"responded {status}", _logger.Entries[^1].Message);
        }

        [Fact]
        public async Task Invoke_WhenTheRequestIsSlow_LogsTheEndAsWarning()
        {
            // Arrange
            RequestLoggingMiddleware sut = new(_ => Task.CompletedTask, _logger, TimeSpan.Zero);

            // Act
            await sut.InvokeAsync(ContextFor("GET", "/slow"));

            // Assert
            Assert.Equal(LogLevel.Warning, _logger.Entries[^1].Level);
        }

        [Fact]
        public async Task Invoke_WhenNextThrows_StillLogsTheEndAndRethrows()
        {
            // Arrange
            RequestLoggingMiddleware sut = new(_ => throw new InvalidOperationException("boom"), _logger);

            // Act & Assert
            _ = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.InvokeAsync(ContextFor("GET", "/x")));
            Assert.Contains("responded", _logger.Entries[^1].Message);
        }

        private sealed class CapturingLogger : ILogger<RequestLoggingMiddleware>
        {
            public record Entry(LogLevel Level, string Message);

            public List<Entry> Entries { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                Entries.Add(new Entry(logLevel, formatter(state, exception)));
        }
    }
}
