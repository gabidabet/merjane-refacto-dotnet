using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Refacto.Dotnet.Data.Contracts;

namespace Refacto.Dotnet.Data.Memory
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>Registers the EF InMemory database and the repositories behind their public contracts.</summary>
        public static IServiceCollection AddMemoryData(this IServiceCollection services, string databaseName = "InMemoryDb")
        {
            _ = services.AddScoped<IOrderRepository, EfOrderRepository>();
            _ = services.AddScoped<IProductRepository, EfProductRepository>();
            _ = services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(databaseName));
            return services;
        }
    }
}
