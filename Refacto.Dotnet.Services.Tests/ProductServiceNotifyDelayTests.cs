using Moq;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services.Tests
{
    public class ProductServiceNotifyDelayTests
    {
        private readonly Mock<INotificationService> _mockNotificationService;
        private readonly Mock<IProductRepository> _mockProducts;
        private readonly IProductService _productService;

        public ProductServiceNotifyDelayTests()
        {
            _mockNotificationService = new Mock<INotificationService>();
            _mockProducts = new Mock<IProductRepository>();
            _productService = ServicesFactory.Create<IProductService>(products: _mockProducts, notifications: _mockNotificationService);
        }

        [Fact]
        public void NotifyDelay_SavesTheProductAndSendsTheDelayNotification()
        {
            // GIVEN
            Product product = new()
            {
                LeadTime = 15,
                Available = 0,
                Type = ProductType.Normal,
                Name = "RJ45 Cable"
            };

            // WHEN
            _productService.NotifyDelay(product.LeadTime, product);

            // THEN
            Assert.Equal(0, product.Available);
            Assert.Equal(15, product.LeadTime);
            _mockProducts.Verify(repo => repo.Save(product), Times.Once());
            _mockNotificationService.Verify(service => service.SendDelayNotification(product.LeadTime, product.Name), Times.Once());
        }
    }
}
