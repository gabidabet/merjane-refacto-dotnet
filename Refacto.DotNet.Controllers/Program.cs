using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using Refacto.Dotnet.Data.Memory;
using Refacto.Dotnet.Services;
using Refacto.DotNet.Controllers.Middleware;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Logs go through OpenTelemetry: written to the console and, when OTEL_EXPORTER_OTLP_ENDPOINT is set, exported over OTLP.
builder.Logging.AddOpenTelemetry(options =>
{
    _ = options.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("Refacto.DotNet.Controllers"));
    options.IncludeFormattedMessage = true;
    options.IncludeScopes = true;
    _ = options.AddConsoleExporter();
    if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
    {
        _ = options.AddOtlpExporter();
    }
});

// Add services to the container.
builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddServices();
builder.Services.AddMemoryData();

WebApplication app = builder.Build();

// Configure the HTTP request pipeline.
// First, so they wrap everything below: the request log is outermost to see the final status code.
_ = app.UseMiddleware<RequestLoggingMiddleware>();
_ = app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    _ = app.UseSwagger();
    _ = app.UseSwaggerUI();
}


app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

namespace Refacto.DotNet.Controllers
{
    public partial class Program { }
}
