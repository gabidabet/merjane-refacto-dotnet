using Moq;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services.Tests
{
    /// <summary>
    /// Characterization tests of <see cref="ProductService"/>: they pin the CURRENT behaviour
    /// (quirks included) so the code can be safely modernized. Every port is mocked,
    /// so persistence is asserted through the repository.
    /// </summary>
    public class ProductServiceTests
    {
        private readonly Mock<INotificationService> _notifications = new();
        private readonly Mock<IProductRepository> _products = new();
        private readonly IProductService _sut;

        public ProductServiceTests()
        {
            _sut = ServicesFactory.Create<IProductService>(products: _products, notifications: _notifications);
        }

        // ---------- NotifyDelay ----------

        [Fact]
        public void NotifyDelay_PersistsLeadTimeAndSendsDelayNotification()
        {
            // Arrange
            Product product = new()
            { Name = "RJ45 Cable", Type = ProductType.Normal, LeadTime = 3, Available = 0 };

            // Act
            _sut.NotifyDelay(15, product);

            // Assert
            Assert.Equal(15, product.LeadTime);
            _products.Verify(repository => repository.Save(product), Times.Once());
            _notifications.Verify(notification => notification.SendDelayNotification(15, "RJ45 Cable"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- Sell ----------

        [Fact]
        public void Sell_DecrementsTheStockAndPersistsIt()
        {
            // Arrange
            Product product = new() { Name = "RJ45 Cable", Type = ProductType.Normal, Available = 2 };

            // Act
            _sut.Sell(product);

            // Assert
            Assert.Equal(1, product.Available);
            _products.Verify(repository => repository.Save(product), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- HandleSeasonalProduct ----------

        [Fact]
        public void HandleSeasonalProduct_WhenRestockWouldArriveAfterSeasonEnd_NotifiesOutOfStockAndKeepsStock()
        {
            // Arrange: now + 30 days > season end (in 10 days)
            Product product = new()
            {
                Name = "Watermelon",
                Type = ProductType.Seasonal,
                LeadTime = 30,
                Available = 5,
                SeasonStartDate = DateTime.Now.AddDays(-20),
                SeasonEndDate = DateTime.Now.AddDays(10)
            };

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert: spec: the product is considered unavailable: the customer is told, the recorded stock is not rewritten
            Assert.Equal(5, product.Available);
            _products.Verify(repository => repository.Save(It.IsAny<Product>()), Times.Never());
            _notifications.Verify(notification => notification.SendOutOfStockNotification("Watermelon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleSeasonalProduct_WhenSeasonNotStartedYet_NotifiesOutOfStockAndKeepsStock()
        {
            // Arrange: season starts in 30 days, ends in 90, restock lead time is short
            Product product = new()
            {
                Name = "Grapes",
                Type = ProductType.Seasonal,
                LeadTime = 5,
                Available = 7,
                SeasonStartDate = DateTime.Now.AddDays(30),
                SeasonEndDate = DateTime.Now.AddDays(90)
            };

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert
            Assert.Equal(7, product.Available);
            _products.Verify(repository => repository.Save(It.IsAny<Product>()), Times.Never());
            _notifications.Verify(notification => notification.SendOutOfStockNotification("Grapes"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleSeasonalProduct_OnLastDayOfSeasonWithNoLeadTime_NotifiesDelayNotUnavailable()
        {
            // Arrange: the restock lands today, and today is still part of the season: it does not "exceed" the season
            Product product = new()
            {
                Name = "Peach",
                Type = ProductType.Seasonal,
                LeadTime = 0,
                Available = 0,
                SeasonStartDate = DateTime.Today.AddDays(-30),
                SeasonEndDate = DateTime.Today
            };

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert
            _notifications.Verify(notification => notification.SendDelayNotification(0, "Peach"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleSeasonalProduct_WhenInSeasonAndRestockFitsInSeason_NotifiesDelay()
        {
            // Arrange: in season, plenty of time left, but no stock was available
            Product product = new()
            {
                Name = "Strawberry",
                Type = ProductType.Seasonal,
                LeadTime = 5,
                Available = 0,
                SeasonStartDate = DateTime.Now.AddDays(-10),
                SeasonEndDate = DateTime.Now.AddDays(60)
            };

            // Act
            _sut.HandleSeasonalProduct(product);

            // Assert
            _notifications.Verify(notification => notification.SendDelayNotification(5, "Strawberry"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        // ---------- HandleExpiredProduct ----------

        [Fact]
        public void HandleExpiredProduct_WhenExpired_NotifiesExpirationAndKeepsStock()
        {
            // Arrange
            DateTime expiry = DateTime.Now.AddDays(-2);
            Product product = new()
            {
                Name = "Milk",
                Type = ProductType.Expirable,
                Available = 6,
                ExpiryDate = expiry
            };

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert: spec: expired products are no longer available: the customer is told, the recorded stock is not rewritten
            Assert.Equal(6, product.Available);
            _products.Verify(repository => repository.Save(It.IsAny<Product>()), Times.Never());
            _notifications.Verify(notification => notification.SendExpirationNotification("Milk", expiry), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenOutOfStockButNotExpired_NotifiesDelayLikeANormalProduct()
        {
            // Arrange: spec: sold normally as long as not expired; not expired, so it is simply out of stock
            Product product = new()
            {
                Name = "Yogurt",
                Type = ProductType.Expirable,
                Available = 0,
                LeadTime = 4,
                ExpiryDate = DateTime.Now.AddDays(10)
            };

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.Verify(notification => notification.SendDelayNotification(4, "Yogurt"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenOutOfStockNotExpiredAndNoLeadTime_DoesNothing()
        {
            // Arrange: same as a NORMAL product without lead time
            Product product = new()
            {
                Name = "Cream",
                Type = ProductType.Expirable,
                Available = 0,
                LeadTime = 0,
                ExpiryDate = DateTime.Now.AddDays(10)
            };

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenExpiringToday_IsNotConsideredExpired()
        {
            // Arrange: only a PASSED expiry date makes the product unavailable
            Product product = new()
            {
                Name = "Eggs",
                Type = ProductType.Expirable,
                Available = 0,
                LeadTime = 2,
                ExpiryDate = DateTime.Today
            };

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.Verify(notification => notification.SendDelayNotification(2, "Eggs"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public void HandleExpiredProduct_WhenOutOfStockWithoutExpiryDate_DoesNotCrash()
        {
            // Arrange: no expiry date means it cannot have expired
            Product product = new()
            {
                Name = "Honey",
                Type = ProductType.Expirable,
                Available = 0,
                LeadTime = 6,
                ExpiryDate = null
            };

            // Act
            _sut.HandleExpiredProduct(product);

            // Assert
            _notifications.Verify(notification => notification.SendDelayNotification(6, "Honey"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }
    }
}
