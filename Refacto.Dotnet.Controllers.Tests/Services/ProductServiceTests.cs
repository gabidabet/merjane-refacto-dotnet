using Microsoft.EntityFrameworkCore;
using Moq;
using Refacto.DotNet.Controllers.Database.Context;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Repositories.Impl;
using Refacto.DotNet.Controllers.Services;
using Refacto.DotNet.Controllers.Services.Impl;

namespace Refacto.DotNet.Controllers.Tests.Services
{
    /// <summary>
    /// Characterization tests of <see cref="ProductService"/>: they pin the CURRENT behaviour
    /// (quirks included) so the code can be safely modernized. Uses a real EF InMemory context
    /// instead of mocking DbContext, so persistence is asserted, not just SaveChanges calls.
    /// </summary>
    public class ProductServiceTests : IDisposable
    {
        private readonly Mock<INotificationService> _notifications = new();
        private readonly AppDbContext _context;
        private readonly ProductService _sut;

        public ProductServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"ProductServiceTests-{Guid.NewGuid()}")
                .Options;
            _context = new AppDbContext(options);
            _sut = new ProductService(_notifications.Object, new EfProductRepository(_context));
        }

        public void Dispose() => _context.Dispose();

        // ---------- NotifyDelay ----------

        [Fact]
        public void NotifyDelay_PersistsLeadTimeAndSendsDelayNotification()
        {
            // Arrange
            Product product = Persist(new Product { Name = "RJ45 Cable", Type = "NORMAL", LeadTime = 3, Available = 0 });

            // Act
            _sut.NotifyDelay(15, product);

            // Assert
            Assert.Equal(15, Reload(product).LeadTime);
            _notifications.Verify(n => n.SendDelayNotification(15, "RJ45 Cable"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- HandleSeasonalProduct ----------

        [Fact]
        public void HandleSeasonalProduct_WhenRestockWouldArriveAfterSeasonEnd_NotifiesOutOfStockAndZeroesStock()
        {
            // Arrange: now + 30 days > season end (in 10 days)
            Product product = Persist(new Product
            {
                Name = "Watermelon", Type = "SEASONAL", LeadTime = 30, Available = 5,
                SeasonStartDate = DateTime.Now.AddDays(-20), SeasonEndDate = DateTime.Now.AddDays(10)
            });

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert
            Assert.Equal(0, Reload(product).Available);
            _notifications.Verify(n => n.SendOutOfStockNotification("Watermelon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleSeasonalProduct_WhenSeasonNotStartedYet_NotifiesOutOfStockAndKeepsStock()
        {
            // Arrange: season starts in 30 days, ends in 90, restock lead time is short
            Product product = Persist(new Product
            {
                Name = "Grapes", Type = "SEASONAL", LeadTime = 5, Available = 7,
                SeasonStartDate = DateTime.Now.AddDays(30), SeasonEndDate = DateTime.Now.AddDays(90)
            });

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert
            Assert.Equal(7, Reload(product).Available);
            _notifications.Verify(n => n.SendOutOfStockNotification("Grapes"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleSeasonalProduct_WhenInSeasonAndRestockFitsInSeason_NotifiesDelay()
        {
            // Arrange: in season, plenty of time left, but no stock was available
            Product product = Persist(new Product
            {
                Name = "Strawberry", Type = "SEASONAL", LeadTime = 5, Available = 0,
                SeasonStartDate = DateTime.Now.AddDays(-10), SeasonEndDate = DateTime.Now.AddDays(60)
            });

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert
            _notifications.Verify(n => n.SendDelayNotification(5, "Strawberry"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- HandleExpiredProduct ----------

        [Fact]
        public void HandleExpiredProduct_WhenInStockAndNotExpired_DecrementsStockWithoutNotification()
        {
            // Arrange
            Product product = Persist(new Product
            {
                Name = "Butter", Type = "EXPIRABLE", Available = 3, ExpiryDate = DateTime.Now.AddDays(10)
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            Assert.Equal(2, Reload(product).Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenExpired_NotifiesExpirationAndZeroesStock()
        {
            // Arrange
            DateTime expiry = DateTime.Now.AddDays(-2);
            Product product = Persist(new Product
            {
                Name = "Milk", Type = "EXPIRABLE", Available = 6, ExpiryDate = expiry
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            Assert.Equal(0, Reload(product).Available);
            _notifications.Verify(n => n.SendExpirationNotification("Milk", expiry), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenOutOfStockButNotExpired_NotifiesExpiration()
        {
            // Arrange (quirk: "expiration" notification is also sent for an empty, still valid product)
            DateTime expiry = DateTime.Now.AddDays(10);
            Product product = Persist(new Product
            {
                Name = "Yogurt", Type = "EXPIRABLE", Available = 0, ExpiryDate = expiry
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            Assert.Equal(0, Reload(product).Available);
            _notifications.Verify(n => n.SendExpirationNotification("Yogurt", expiry), Times.Once());
        }

        // ---------- helpers ----------

        private Product Persist(Product product)
        {
            _ = _context.Products.Add(product);
            _ = _context.SaveChanges();
            return product;
        }

        private Product Reload(Product product)
        {
            _context.ChangeTracker.Clear();
            return _context.Products.AsNoTracking().Single(p => p.Id == product.Id);
        }
    }
}
