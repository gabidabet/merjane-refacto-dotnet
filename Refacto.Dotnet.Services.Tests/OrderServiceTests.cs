using Moq;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services.Tests
{
    /// <summary>Unit tests of the order service with the repository mocked.</summary>
    public class OrderServiceTests
    {
        private readonly Mock<IOrderRepository> _orders = new();
        private readonly IOrderService _sut;

        public OrderServiceTests()
        {
            _sut = ServicesFactory.Create<IOrderService>(_orders);
        }

        [Fact]
        public void GetWithItems_ReturnsTheOrderOfTheRepository()
        {
            // Arrange
            Order order = new() { Id = 7, Items = new List<Product>() };
            _ = _orders.Setup(repository => repository.GetWithItems(7)).Returns(order);

            // Act
            Order? result = _sut.GetWithItems(7);

            // Assert
            Assert.Same(order, result);
        }

        [Fact]
        public void GetWithItems_WhenTheOrderDoesNotExist_ReturnsNull()
        {
            // Arrange
            _ = _orders.Setup(repository => repository.GetWithItems(7)).Returns((Order?)null);

            // Act & Assert
            Assert.Null(_sut.GetWithItems(7));
        }
    }
}
