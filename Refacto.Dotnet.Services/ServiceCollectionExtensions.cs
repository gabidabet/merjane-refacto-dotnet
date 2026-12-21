using Microsoft.Extensions.DependencyInjection;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>Registers the service implementations behind their public contracts.</summary>
        public static IServiceCollection AddServices(this IServiceCollection services)
        {
            _ = services.AddScoped<IProductService, ProductService>();
            _ = services.AddScoped<IOrderService, OrderService>();
            _ = services.AddScoped<IProcessOrderUseCase, ProcessOrderUseCase>();
            _ = services.AddScoped<INotificationService, NotificationService>();
            return services;
        }
    }
}
