using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services.Tests
{
    /// <summary>
    /// Builds the services through their public composition root (<c>AddServices</c>) with every port mocked,
    /// so the implementations can stay internal.
    /// </summary>
    internal static class ServicesFactory
    {
        public static T Create<T>(
            Mock<IOrderRepository>? orders = null,
            Mock<IProductRepository>? products = null,
            Mock<INotificationService>? notifications = null,
            Mock<IOrderService>? orderService = null,
            Mock<IProductService>? productService = null) where T : notnull
        {
            ServiceCollection services = new();
            _ = services.AddServices();
            _ = services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
            // Registered last: they replace the real implementations.
            _ = services.AddSingleton((orders ?? new Mock<IOrderRepository>()).Object);
            _ = services.AddSingleton((products ?? new Mock<IProductRepository>()).Object);
            _ = services.AddSingleton((notifications ?? new Mock<INotificationService>()).Object);
            if (orderService is not null)
            {
                _ = services.AddSingleton(orderService.Object);
            }

            if (productService is not null)
            {
                _ = services.AddSingleton(productService.Object);
            }

            return services.BuildServiceProvider().GetRequiredService<T>();
        }
    }
}
