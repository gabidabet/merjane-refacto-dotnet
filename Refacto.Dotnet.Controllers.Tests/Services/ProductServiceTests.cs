using Microsoft.EntityFrameworkCore;
using Moq;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Data.Memory;
using Refacto.Dotnet.Services;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Controllers.Tests.Services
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
            Product product = Persist(new Product { Name = "RJ45 Cable", Type = ProductType.Normal, LeadTime = 3, Available = 0 });

            // Act
            _sut.NotifyDelay(15, product);

            // Assert
            Assert.Equal(15, Reload(product).LeadTime);
            _notifications.Verify(n => n.SendDelayNotification(15, "RJ45 Cable"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- HandleSeasonalProduct ----------

        [Fact]
        public void HandleSeasonalProduct_WhenRestockWouldArriveAfterSeasonEnd_NotifiesOutOfStockAndKeepsStock()
        {
            // Arrange: now + 30 days > season end (in 10 days)
            Product product = Persist(new Product
            {
                Name = "Watermelon", Type = ProductType.Seasonal, LeadTime = 30, Available = 5,
                SeasonStartDate = DateTime.Now.AddDays(-20), SeasonEndDate = DateTime.Now.AddDays(10)
            });

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert: spec "considéré comme non disponible": the customer is told, the recorded stock is not rewritten
            Assert.Equal(5, Reload(product).Available);
            _notifications.Verify(n => n.SendOutOfStockNotification("Watermelon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleSeasonalProduct_WhenSeasonNotStartedYet_NotifiesOutOfStockAndKeepsStock()
        {
            // Arrange: season starts in 30 days, ends in 90, restock lead time is short
            Product product = Persist(new Product
            {
                Name = "Grapes", Type = ProductType.Seasonal, LeadTime = 5, Available = 7,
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
        public void HandleSeasonalProduct_OnLastDayOfSeasonWithNoLeadTime_NotifiesDelayNotUnavailable()
        {
            // Arrange: the restock lands today, and today is still part of the season: it does not "exceed" the season
            Product product = Persist(new Product
            {
                Name = "Peach", Type = ProductType.Seasonal, LeadTime = 0, Available = 0,
                SeasonStartDate = DateTime.Today.AddDays(-30), SeasonEndDate = DateTime.Today
            });

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert
            _notifications.Verify(n => n.SendDelayNotification(0, "Peach"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleSeasonalProduct_WhenInSeasonAndRestockFitsInSeason_NotifiesDelay()
        {
            // Arrange: in season, plenty of time left, but no stock was available
            Product product = Persist(new Product
            {
                Name = "Strawberry", Type = ProductType.Seasonal, LeadTime = 5, Available = 0,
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
        public void HandleExpiredProduct_WhenExpired_NotifiesExpirationAndKeepsStock()
        {
            // Arrange
            DateTime expiry = DateTime.Now.AddDays(-2);
            Product product = Persist(new Product
            {
                Name = "Milk", Type = ProductType.Expirable, Available = 6, ExpiryDate = expiry
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert: spec "ne sont plus disponibles": the customer is told, the recorded stock is not rewritten
            Assert.Equal(6, Reload(product).Available);
            _notifications.Verify(n => n.SendExpirationNotification("Milk", expiry), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenOutOfStockButNotExpired_NotifiesDelayLikeANormalProduct()
        {
            // Arrange: spec "vendus normalement tant qu'ils n'ont pas expiré": not expired, so it is simply out of stock
            Product product = Persist(new Product
            {
                Name = "Yogurt", Type = ProductType.Expirable, Available = 0, LeadTime = 4, ExpiryDate = DateTime.Now.AddDays(10)
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.Verify(n => n.SendDelayNotification(4, "Yogurt"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenOutOfStockNotExpiredAndNoLeadTime_DoesNothing()
        {
            // Arrange: same as a NORMAL product without lead time
            Product product = Persist(new Product
            {
                Name = "Cream", Type = ProductType.Expirable, Available = 0, LeadTime = 0, ExpiryDate = DateTime.Now.AddDays(10)
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenExpiringToday_IsNotConsideredExpired()
        {
            // Arrange: only a PASSED expiry date makes the product unavailable
            Product product = Persist(new Product
            {
                Name = "Eggs", Type = ProductType.Expirable, Available = 0, LeadTime = 2, ExpiryDate = DateTime.Today
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.Verify(n => n.SendDelayNotification(2, "Eggs"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenOutOfStockWithoutExpiryDate_DoesNotCrash()
        {
            // Arrange: no expiry date means it cannot have expired
            Product product = Persist(new Product
            {
                Name = "Honey", Type = ProductType.Expirable, Available = 0, LeadTime = 6, ExpiryDate = null
            });

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.Verify(n => n.SendDelayNotification(6, "Honey"), Times.Once());
            _notifications.VerifyNoOtherCalls();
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
