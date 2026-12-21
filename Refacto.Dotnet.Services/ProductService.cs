using Microsoft.Extensions.Logging;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    internal class ProductService : IProductService
    {
        private readonly INotificationService _notificationService;
        private readonly IProductRepository _products;
        private readonly ILogger<ProductService> _logger;

        public ProductService(INotificationService notificationService, IProductRepository products, ILogger<ProductService> logger)
        {
            _notificationService = notificationService;
            _products = products;
            _logger = logger;
        }

        public void NotifyDelay(int leadTime, Product product)
        {
            product.LeadTime = leadTime;
            _products.Save(product);
            _notificationService.SendDelayNotification(leadTime, product.Name);
            _logger.LogInformation("Delay notification sent for product {ProductId} ({ProductName}): lead time {LeadTime} days", product.Id, product.Name, leadTime);
        }

        public void Sell(Product product)
        {
            int before = product.Available;
            product.Available -= 1;
            _products.Save(product);
            _logger.LogInformation("Sold one unit of product {ProductId} ({ProductName}): stock {StockBefore} -> {StockAfter}", product.Id, product.Name, before, product.Available);
        }

        public void HandleSeasonalProduct(Product product)
        {
            DateTime today = DateTime.Today;
            if (today.AddDays(product.LeadTime) > product.SeasonEndDate?.Date)
            {
                // Unavailable: the restock would come after the season. Only the customer is told.
                _notificationService.SendOutOfStockNotification(product.Name);
                _logger.LogInformation("Seasonal product {ProductId} ({ProductName}) unavailable: restock in {LeadTime} days would come after the season end {SeasonEnd:yyyy-MM-dd}; out-of-stock notification sent", product.Id, product.Name, product.LeadTime, product.SeasonEndDate);
            }
            else if (product.SeasonStartDate?.Date > today)
            {
                _notificationService.SendOutOfStockNotification(product.Name);
                _logger.LogInformation("Seasonal product {ProductId} ({ProductName}) unavailable: the season starts on {SeasonStart:yyyy-MM-dd}; out-of-stock notification sent", product.Id, product.Name, product.SeasonStartDate);
            }
            else
            {
                NotifyDelay(product.LeadTime, product);
            }
        }

        public void HandleExpiredProduct(Product product)
        {
            if (product.ExpiryDate is DateTime expiry && expiry.Date < DateTime.Today)
            {
                _notificationService.SendExpirationNotification(product.Name, expiry);
                _logger.LogInformation("Expirable product {ProductId} ({ProductName}) expired on {ExpiryDate:yyyy-MM-dd}; expiration notification sent", product.Id, product.Name, expiry);
            }
            else if (product.LeadTime > 0)
            {
                // Not expired, so only out of stock: same as a NORMAL product.
                NotifyDelay(product.LeadTime, product);
            }
            else
            {
                _logger.LogInformation("Expirable product {ProductId} ({ProductName}) is out of stock without lead time: nobody is notified", product.Id, product.Name);
            }
        }
    }
}
