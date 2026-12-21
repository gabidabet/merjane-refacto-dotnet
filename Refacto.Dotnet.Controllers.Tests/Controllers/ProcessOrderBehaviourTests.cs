using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Data.Memory;
using Refacto.Dotnet.Services.Contracts;
using Refacto.DotNet.Controllers;
using Refacto.DotNet.Controllers.Dtos.Product;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>
    /// Characterization tests of POST /orders/{id}/processOrder, one behaviour per test.
    /// They pin the CURRENT behaviour end to end (HTTP -> controller -> service -> InMemory DB).
    /// </summary>
    [Collection("Sequential")]
    public class ProcessOrderBehaviourTests : IDisposable
    {
        private readonly Mock<INotificationService> _notifications = new();
        private readonly WebApplicationFactory<Program> _factory;
        private readonly HttpClient _client;
        private readonly IServiceScope _scope;
        private readonly AppDbContext _context;

        public ProcessOrderBehaviourTests()
        {
            string databaseName = $"ProcessOrderBehaviourTests-{Guid.NewGuid()}";
            _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    ServiceDescriptor? options = services.SingleOrDefault(descriptor => descriptor.ServiceType == typeof(DbContextOptions<AppDbContext>));
                    if (options != null)
                    {
                        _ = services.Remove(options);
                    }
                    _ = services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(databaseName));
                    _ = services.AddScoped(_ => _notifications.Object);
                }));
            _client = _factory.CreateClient();
            _scope = _factory.Services.CreateScope();
            _context = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
        }

        public void Dispose()
        {
            _scope.Dispose();
            _client.Dispose();
            _factory.Dispose();
            GC.SuppressFinalize(this);
        }

        // ---------- response ----------

        [Fact]
        public async Task ProcessOrder_ReturnsOkWithOrderId()
        {
            // Arrange
            Order order = await PersistOrder(new Product { Name = "USB Cable", Type = ProductType.Normal, Available = 1 });

            // Act
            HttpResponseMessage response = await Post(order.Id);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            ProcessOrderResponse? body = await response.Content.ReadFromJsonAsync<ProcessOrderResponse>();
            Assert.Equal(order.Id, body!.Id);
        }

        [Fact]
        public async Task ProcessOrder_WhenOrderHasNoItems_ReturnsOkAndSendsNothing()
        {
            // Arrange
            Order order = await PersistOrder();

            // Act
            HttpResponseMessage response = await Post(order.Id);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_WhenOrderDoesNotExist_CurrentlyFailsWithServerError()
        {
            // Arrange: known defect, order is null -> NullReferenceException (a 404 would be expected)
            const long unknownOrderId = 9999;

            // Act
            HttpResponseMessage response = await Post(unknownOrderId);

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            // the global exception middleware answers with a generic problem+json
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }

        // ---------- NORMAL ----------

        [Fact]
        public async Task ProcessOrder_NormalProductInStock_DecrementsStockWithoutNotification()
        {
            // Arrange
            Order order = await PersistOrder(new Product { Name = "USB Cable", Type = ProductType.Normal, Available = 30, LeadTime = 15 });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(29, Reload("USB Cable").Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_NormalProductOutOfStock_NotifiesDelay()
        {
            // Arrange
            Order order = await PersistOrder(new Product { Name = "USB Dongle", Type = ProductType.Normal, Available = 0, LeadTime = 10 });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(0, Reload("USB Dongle").Available);
            _notifications.Verify(notification => notification.SendDelayNotification(10, "USB Dongle"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_NormalProductOutOfStockWithoutLeadTime_DoesNothing()
        {
            // Arrange
            Order order = await PersistOrder(new Product { Name = "Discontinued", Type = ProductType.Normal, Available = 0, LeadTime = 0 });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(0, Reload("Discontinued").Available);
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- SEASONAL ----------

        [Fact]
        public async Task ProcessOrder_SeasonalProductInSeasonAndInStock_DecrementsStock()
        {
            // Arrange
            Order order = await PersistOrder(new Product
            {
                Name = "Watermelon",
                Type = ProductType.Seasonal,
                Available = 30,
                LeadTime = 15,
                SeasonStartDate = DateTime.Now.AddDays(-2),
                SeasonEndDate = DateTime.Now.AddDays(58)
            });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(29, Reload("Watermelon").Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_SeasonalProductBeforeSeason_NotifiesOutOfStockAndKeepsStock()
        {
            // Arrange
            Order order = await PersistOrder(new Product
            {
                Name = "Grapes",
                Type = ProductType.Seasonal,
                Available = 30,
                LeadTime = 15,
                SeasonStartDate = DateTime.Now.AddDays(180),
                SeasonEndDate = DateTime.Now.AddDays(240)
            });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(30, Reload("Grapes").Available);
            _notifications.Verify(notification => notification.SendOutOfStockNotification("Grapes"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_SeasonalProductAfterSeasonEnd_NotifiesOutOfStockAndKeepsStock()
        {
            // Arrange: the season ended 5 days ago, stock is still recorded
            Order order = await PersistOrder(new Product
            {
                Name = "Cherries",
                Type = ProductType.Seasonal,
                Available = 4,
                LeadTime = 30,
                SeasonStartDate = DateTime.Now.AddDays(-60),
                SeasonEndDate = DateTime.Now.AddDays(-5)
            });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(4, Reload("Cherries").Available);
            _notifications.Verify(notification => notification.SendOutOfStockNotification("Cherries"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_SeasonalProductInSeasonButOutOfStock_NotifiesDelay()
        {
            // Arrange
            Order order = await PersistOrder(new Product
            {
                Name = "Strawberry",
                Type = ProductType.Seasonal,
                Available = 0,
                LeadTime = 5,
                SeasonStartDate = DateTime.Now.AddDays(-10),
                SeasonEndDate = DateTime.Now.AddDays(60)
            });

            // Act
            _ = await Post(order.Id);

            // Assert
            _notifications.Verify(notification => notification.SendDelayNotification(5, "Strawberry"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- EXPIRABLE ----------

        [Fact]
        public async Task ProcessOrder_ExpirableProductNotExpiredAndInStock_DecrementsStock()
        {
            // Arrange
            Order order = await PersistOrder(new Product
            {
                Name = "Butter",
                Type = ProductType.Expirable,
                Available = 30,
                LeadTime = 15,
                ExpiryDate = DateTime.Now.AddDays(26)
            });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(29, Reload("Butter").Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_ExpirableProductExpired_NotifiesExpirationAndKeepsStock()
        {
            // Arrange
            DateTime expiry = DateTime.Now.AddDays(-2);
            Order order = await PersistOrder(new Product
            {
                Name = "Milk",
                Type = ProductType.Expirable,
                Available = 6,
                LeadTime = 90,
                ExpiryDate = expiry
            });

            // Act
            _ = await Post(order.Id);

            // Assert
            Assert.Equal(6, Reload("Milk").Available);
            _notifications.Verify(notification => notification.SendExpirationNotification("Milk", expiry), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- other ----------

        [Fact]
        public async Task ProcessOrder_UnknownProductType_LeavesProductUntouched()
        {
            // Arrange
            Order order = await PersistOrder(new Product { Name = "Mystery", Type = ProductType.Unknown, Available = 5, LeadTime = 2 });

            // Act
            HttpResponseMessage response = await Post(order.Id);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(5, Reload("Mystery").Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ProcessOrder_OnlyAffectsProductsOfTheRequestedOrder()
        {
            // Arrange
            _ = await PersistOrder(new Product { Name = "Other order item", Type = ProductType.Normal, Available = 10 });
            Order target = await PersistOrder(new Product { Name = "Target item", Type = ProductType.Normal, Available = 10 });

            // Act
            _ = await Post(target.Id);

            // Assert
            Assert.Equal(9, Reload("Target item").Available);
            Assert.Equal(10, Reload("Other order item").Available);
        }

        // ---------- helpers ----------

        private async Task<HttpResponseMessage> Post(long orderId) =>
            await _client.PostAsync($"/orders/{orderId}/processOrder", null);

        private async Task<Order> PersistOrder(params Product[] products)
        {
            Order order = new() { Items = new HashSet<Product>(products) };
            _ = await _context.Orders.AddAsync(order);
            _ = await _context.SaveChangesAsync();
            _context.ChangeTracker.Clear();
            return order;
        }

        private Product Reload(string name)
        {
            _context.ChangeTracker.Clear();
            return _context.Products.AsNoTracking().Single(product => product.Name == name);
        }
    }
}
