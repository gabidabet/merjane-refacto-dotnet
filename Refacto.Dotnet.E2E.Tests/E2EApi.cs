using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;
using Refacto.DotNet.Controllers;

namespace Refacto.Dotnet.E2E.Tests
{
    /// <summary>
    /// Boots the real application (Program, middleware, controllers, services) and swaps only the
    /// outside world: a fixed order served for <see cref="KnownOrderId"/>, a no-op product store
    /// and a mocked notification port. Only public ports are replaced, so no InternalsVisibleTo is needed.
    /// </summary>
    public sealed class E2EApi : IDisposable
    {
        public const long KnownOrderId = 1;

        private readonly WebApplicationFactory<Program> _factory;

        public HttpClient Client { get; }

        public E2EApi()
        {
            _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    _ = services.AddScoped<IOrderRepository, FixedOrderRepository>();
                    _ = services.AddScoped<IProductRepository, NoOpProductRepository>();
                    _ = services.AddScoped(_ => new Mock<INotificationService>().Object);
                }));
            Client = _factory.CreateClient();
        }

        public void Dispose()
        {
            Client.Dispose();
            _factory.Dispose();
        }

        private sealed class FixedOrderRepository : IOrderRepository
        {
            public Order? GetWithItems(long orderId) => orderId != KnownOrderId
                ? null
                : new Order
                {
                    Id = KnownOrderId,
                    Items = new HashSet<Product>
                    {
                        new() { Id = 1, Name = "USB Cable", Type = ProductType.Normal, Available = 1000, LeadTime = 5 },
                        new() { Id = 2, Name = "Butter", Type = ProductType.Expirable, Available = 1000, LeadTime = 5, ExpiryDate = DateTime.Now.AddDays(10) },
                    },
                };
        }

        private sealed class NoOpProductRepository : IProductRepository
        {
            public void Save(Product product)
            {
            }
        }
    }
}
