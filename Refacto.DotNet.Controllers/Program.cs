using Refacto.DotNet.Controllers.Middleware;
using Refacto.Dotnet.Data.Memory;
using Refacto.Dotnet.Services;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddServices();
builder.Services.AddMemoryData();

WebApplication app = builder.Build();

// Configure the HTTP request pipeline.
// First, so it wraps everything below.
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
