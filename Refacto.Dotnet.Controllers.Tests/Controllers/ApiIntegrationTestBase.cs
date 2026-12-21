using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Refacto.DotNet.Controllers;
using Refacto.Dotnet.Data.Memory;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>
    /// Boots the real API in memory with an isolated database per test and a mocked
    /// notification port. Derive from it to write user-scenario integration tests.
    /// </summary>
    public abstract class ApiIntegrationTestBase : IDisposable
    {
        protected Mock<INotificationService> Notifications { get; } = new();
        protected HttpClient Client { get; }

        private readonly WebApplicationFactory<Program> _factory;
        private readonly IServiceScope _scope;
        private readonly AppDbContext _context;

        protected ApiIntegrationTestBase()
        {
            string databaseName = $"{GetType().Name}-{Guid.NewGuid()}";
            _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    ServiceDescriptor? options = services.SingleOrDefault(descriptor => descriptor.ServiceType == typeof(DbContextOptions<AppDbContext>));
                    if (options != null)
                    {
                        _ = services.Remove(options);
                    }
                    _ = services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(databaseName));
                    _ = services.AddScoped(_ => Notifications.Object);
                }));
            Client = _factory.CreateClient();
            _scope = _factory.Services.CreateScope();
            _context = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
        }

        public void Dispose()
        {
            _scope.Dispose();
            Client.Dispose();
            _factory.Dispose();
            GC.SuppressFinalize(this);
        }

        protected async Task<HttpResponseMessage> ProcessOrder(long orderId) =>
            await Client.PostAsync($"/orders/{orderId}/processOrder", null);

        protected async Task<Order> PersistOrder(params Product[] products)
        {
            Order order = new() { Items = new HashSet<Product>(products) };
            _ = await _context.Orders.AddAsync(order);
            _ = await _context.SaveChangesAsync();
            _context.ChangeTracker.Clear();
            return order;
        }

        protected async Task<Order[]> PersistOrders(params Order[] orders)
        {
            await _context.Orders.AddRangeAsync(orders);
            _ = await _context.SaveChangesAsync();
            _context.ChangeTracker.Clear();
            return orders;
        }

        protected Product Reload(string name)
        {
            _context.ChangeTracker.Clear();
            return _context.Products.AsNoTracking().Single(product => product.Name == name);
        }
    }
}
