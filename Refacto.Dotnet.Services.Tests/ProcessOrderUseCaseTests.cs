using Moq;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services.Tests
{
    /// <summary>Unit tests of the order use case with every port mocked (no web host, no DB).</summary>
    public class ProcessOrderUseCaseTests
    {
        private readonly Mock<IOrderRepository> _orders = new();
        private readonly Mock<IProductRepository> _products = new();
        private readonly Mock<IProductService> _productService = new();
        private readonly IProcessOrderUseCase _sut;

        public ProcessOrderUseCaseTests()
        {
            _sut = ServicesFactory.Create<IProcessOrderUseCase>(_orders, _products, productService: _productService);
        }

        private Product GivenOrderWith(Product product)
        {
            _ = _orders.Setup(o => o.GetWithItems(7)).Returns(new Order { Id = 7, Items = new List<Product> { product } });
            return product;
        }

        [Fact]
        public void Execute_ReturnsTheOrderId()
        {
            // Arrange
            _ = _orders.Setup(o => o.GetWithItems(7)).Returns(new Order { Id = 7, Items = new List<Product>() });

            // Act
            long id = _sut.Execute(7);

            // Assert
            Assert.Equal(7, id);
        }

        [Fact]
        public void Execute_UnknownOrder_Throws()
        {
            // Arrange
            _ = _orders.Setup(o => o.GetWithItems(7)).Returns((Order?)null);

            // Act + Assert
            _ = Assert.Throws<NullReferenceException>(() => _sut.Execute(7));
        }

        [Fact]
        public void Execute_NormalProductInStock_DecrementsAndSaves()
        {
            // Arrange
            Product p = GivenOrderWith(new Product { Type = ProductType.Normal, Available = 2 });

            // Act
            _ = _sut.Execute(7);

            // Assert
            Assert.Equal(1, p.Available);
            _products.Verify(r => r.Save(p), Times.Once);
            _productService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_NormalProductOutOfStockWithLeadTime_NotifiesDelay()
        {
            // Arrange
            Product p = GivenOrderWith(new Product { Type = ProductType.Normal, Available = 0, LeadTime = 4 });

            // Act
            _ = _sut.Execute(7);

            // Assert
            _productService.Verify(s => s.NotifyDelay(4, p), Times.Once);
            _products.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_NormalProductOutOfStockWithoutLeadTime_DoesNothing()
        {
            // Arrange
            _ = GivenOrderWith(new Product { Type = ProductType.Normal, Available = 0, LeadTime = 0 });

            // Act
            _ = _sut.Execute(7);

            // Assert
            _products.VerifyNoOtherCalls();
            _productService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_SeasonalProductInSeasonInStock_DecrementsAndSaves()
        {
            // Arrange
            Product p = GivenOrderWith(new Product
            {
                Type = ProductType.Seasonal, Available = 3,
                SeasonStartDate = DateTime.Now.AddDays(-2), SeasonEndDate = DateTime.Now.AddDays(10)
            });

            // Act
            _ = _sut.Execute(7);

            // Assert
            Assert.Equal(2, p.Available);
            _products.Verify(r => r.Save(p), Times.Once);
        }

        [Theory]
        [InlineData(0, 10)]   // season starts today
        [InlineData(-10, 0)]  // season ends today
        public void Execute_SeasonalProductOnFirstOrLastDayOfSeason_Sells(int startOffsetDays, int endOffsetDays)
        {
            // Arrange: spec: seasonal products are only available during certain periods; the boundary days belong to the season
            Product p = GivenOrderWith(new Product
            {
                Type = ProductType.Seasonal, Available = 3,
                SeasonStartDate = DateTime.Today.AddDays(startOffsetDays), SeasonEndDate = DateTime.Today.AddDays(endOffsetDays)
            });

            // Act
            _ = _sut.Execute(7);

            // Assert
            Assert.Equal(2, p.Available);
            _products.Verify(r => r.Save(p), Times.Once);
            _productService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_SeasonalProductOutOfSeason_DelegatesToProductService()
        {
            // Arrange
            Product p = GivenOrderWith(new Product
            {
                Type = ProductType.Seasonal, Available = 3,
                SeasonStartDate = DateTime.Now.AddDays(30), SeasonEndDate = DateTime.Now.AddDays(60)
            });

            // Act
            _ = _sut.Execute(7);

            // Assert
            _productService.Verify(s => s.HandleSeasonalProduct(p), Times.Once);
            Assert.Equal(3, p.Available);
        }

        [Fact]
        public void Execute_ExpirableProductNotExpiredInStock_DecrementsAndSaves()
        {
            // Arrange
            Product p = GivenOrderWith(new Product { Type = ProductType.Expirable, Available = 2, ExpiryDate = DateTime.Now.AddDays(5) });

            // Act
            _ = _sut.Execute(7);

            // Assert
            Assert.Equal(1, p.Available);
            _products.Verify(r => r.Save(p), Times.Once);
        }

        [Fact]
        public void Execute_ExpirableProductExpiringToday_StillSells()
        {
            // Arrange: spec: expirable products are sold normally as long as they have not expired; the expiry day itself is still valid
            Product p = GivenOrderWith(new Product { Type = ProductType.Expirable, Available = 2, ExpiryDate = DateTime.Today });

            // Act
            _ = _sut.Execute(7);

            // Assert
            Assert.Equal(1, p.Available);
            _products.Verify(r => r.Save(p), Times.Once);
            _productService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_DecrementsStockOnlyAfterEveryProductOfTheOrderWasProcessed()
        {
            // Arrange: spec: at the end of each order, the available stock of every ordered product is decremented
            Product sellable = new() { Name = "A", Type = ProductType.Normal, Available = 2 };
            Product soldOut = new() { Name = "B", Type = ProductType.Normal, Available = 0, LeadTime = 3 };
            _ = _orders.Setup(o => o.GetWithItems(7)).Returns(new Order { Id = 7, Items = new List<Product> { sellable, soldOut } });
            int stockSeenWhileProcessingTheSecondProduct = -1;
            _ = _productService.Setup(s => s.NotifyDelay(3, soldOut)).Callback(() => stockSeenWhileProcessingTheSecondProduct = sellable.Available);

            // Act
            _ = _sut.Execute(7);

            // Assert
            Assert.Equal(2, stockSeenWhileProcessingTheSecondProduct);
            Assert.Equal(1, sellable.Available);
            _products.Verify(r => r.Save(sellable), Times.Once);
        }

        [Fact]
        public void Execute_ExpirableProductExpired_DelegatesToProductService()
        {
            // Arrange
            Product p = GivenOrderWith(new Product { Type = ProductType.Expirable, Available = 2, ExpiryDate = DateTime.Now.AddDays(-1) });

            // Act
            _ = _sut.Execute(7);

            // Assert
            _productService.Verify(s => s.HandleExpiredProduct(p), Times.Once);
            _products.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_UnknownProductType_IsIgnored()
        {
            // Arrange
            Product p = GivenOrderWith(new Product { Type = ProductType.Unknown, Available = 5 });

            // Act
            _ = _sut.Execute(7);

            // Assert
            Assert.Equal(5, p.Available);
            _products.VerifyNoOtherCalls();
            _productService.VerifyNoOtherCalls();
        }
    }
}
