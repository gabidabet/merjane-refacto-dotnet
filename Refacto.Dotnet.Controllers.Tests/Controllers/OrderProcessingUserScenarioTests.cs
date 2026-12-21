using System.Net;
using Moq;
using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>
    /// User-level scenarios: what a client of the API experiences over one or several calls.
    /// </summary>
    [Collection("Sequential")]
    public class OrderProcessingUserScenarioTests : ApiIntegrationTestBase
    {
        [Fact]
        public async Task CustomerOrdersMixedBasket_EachProductFollowsItsOwnRule()
        {
            // Arrange: a basket with one product of every kind and situation
            DateTime milkExpiry = DateTime.Now.AddDays(-2);
            Order order = await PersistOrder(
                new Product { Name = "USB Cable", LeadTime = 15, Available = 30, Type = ProductType.Normal },
                new Product { Name = "USB Dongle", LeadTime = 10, Available = 0, Type = ProductType.Normal },
                new Product { Name = "Butter", LeadTime = 15, Available = 30, Type = ProductType.Expirable, ExpiryDate = DateTime.Now.AddDays(26) },
                new Product { Name = "Milk", LeadTime = 90, Available = 6, Type = ProductType.Expirable, ExpiryDate = milkExpiry },
                new Product { Name = "Watermelon", LeadTime = 15, Available = 30, Type = ProductType.Seasonal, SeasonStartDate = DateTime.Now.AddDays(-2), SeasonEndDate = DateTime.Now.AddDays(58) },
                new Product { Name = "Grapes", LeadTime = 15, Available = 30, Type = ProductType.Seasonal, SeasonStartDate = DateTime.Now.AddDays(180), SeasonEndDate = DateTime.Now.AddDays(240) });

            // Act
            HttpResponseMessage response = await ProcessOrder(order.Id);

            // Assert: stock
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(29, Reload("USB Cable").Available);
            Assert.Equal(0, Reload("USB Dongle").Available);
            Assert.Equal(29, Reload("Butter").Available);
            Assert.Equal(6, Reload("Milk").Available);
            Assert.Equal(29, Reload("Watermelon").Available);
            Assert.Equal(30, Reload("Grapes").Available);

            // Assert: exactly the expected notifications, nothing else
            Notifications.Verify(notification => notification.SendDelayNotification(10, "USB Dongle"), Times.Once());
            Notifications.Verify(notification => notification.SendExpirationNotification("Milk", milkExpiry), Times.Once());
            Notifications.Verify(notification => notification.SendOutOfStockNotification("Grapes"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task CustomerSubmitsSameOrderTwice_StockIsDecrementedTwice()
        {
            // Arrange (no idempotency today: documents current behaviour)
            Order order = await PersistOrder(new Product { Name = "USB Cable", Type = ProductType.Normal, Available = 10 });

            // Act
            _ = await ProcessOrder(order.Id);
            _ = await ProcessOrder(order.Id);

            // Assert
            Assert.Equal(8, Reload("USB Cable").Available);
        }

        [Fact]
        public async Task TwoCustomersOrderTheSameProduct_EachOrderConsumesOneUnit()
        {
            // Arrange
            Product shared = new() { Name = "USB Cable", Type = ProductType.Normal, Available = 10 };
            Order[] orders = await PersistOrders(
                new Order { Items = new HashSet<Product> { shared } },
                new Order { Items = new HashSet<Product> { shared } });

            // Act
            _ = await ProcessOrder(orders[0].Id);
            _ = await ProcessOrder(orders[1].Id);

            // Assert
            Assert.Equal(8, Reload("USB Cable").Available);
        }

        [Fact]
        public async Task LastUnitIsSold_NextOrderTriggersDelayNotification()
        {
            // Arrange
            Order order = await PersistOrder(new Product { Name = "USB Cable", Type = ProductType.Normal, Available = 1, LeadTime = 7 });

            // Act
            _ = await ProcessOrder(order.Id);
            Notifications.VerifyNoOtherCalls();
            _ = await ProcessOrder(order.Id);

            // Assert
            Assert.Equal(0, Reload("USB Cable").Available);
            Notifications.Verify(notification => notification.SendDelayNotification(7, "USB Cable"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ExpirableProductGoesOutOfStock_CustomerIsToldTheDelayNotThatItExpiredOnTheFollowingOrder()
        {
            // Arrange: only 1 unit left of a valid product
            DateTime expiry = DateTime.Now.AddDays(5);
            Order order = await PersistOrder(new Product { Name = "Yogurt", Type = ProductType.Expirable, Available = 1, LeadTime = 3, ExpiryDate = expiry });

            // Act
            _ = await ProcessOrder(order.Id);
            _ = await ProcessOrder(order.Id);

            // Assert
            Assert.Equal(0, Reload("Yogurt").Available);
            Notifications.Verify(notification => notification.SendDelayNotification(3, "Yogurt"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ClientCallsEndpointWithWrongVerb_GetsMethodNotAllowed()
        {
            // Arrange
            Order order = await PersistOrder(new Product { Name = "USB Cable", Type = ProductType.Normal, Available = 1 });

            // Act
            HttpResponseMessage response = await Client.GetAsync($"/orders/{order.Id}/processOrder");

            // Assert
            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
            Assert.Equal(1, Reload("USB Cable").Available);
        }

        [Fact]
        public async Task ClientCallsEndpointWithNonNumericOrderId_GetsBadRequestOrNotFound()
        {
            // Arrange
            const string invalidId = "abc";

            // Act
            HttpResponseMessage response = await Client.PostAsync($"/orders/{invalidId}/processOrder", null);

            // Assert
            Assert.True(
                response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound,
                $"Unexpected status {response.StatusCode}");
        }
    }
}
