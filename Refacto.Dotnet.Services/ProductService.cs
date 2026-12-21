using Microsoft.Extensions.Logging;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    internal class ProductService : IProductService
    {
        private readonly INotificationService _ns;
        private readonly IProductRepository _products;
        private readonly ILogger<ProductService> _logger;

        public ProductService(INotificationService ns, IProductRepository products, ILogger<ProductService> logger)
        {
            _ns = ns;
            _products = products;
            _logger = logger;
        }

        public void NotifyDelay(int leadTime, Product p)
        {
            p.LeadTime = leadTime;
            _products.Save(p);
            _ns.SendDelayNotification(leadTime, p.Name);
            _logger.LogInformation("Delay notification sent for product {ProductId} ({ProductName}): lead time {LeadTime} days", p.Id, p.Name, leadTime);
        }

        public void Sell(Product p)
        {
            int before = p.Available;
            p.Available -= 1;
            _products.Save(p);
            _logger.LogInformation("Sold one unit of product {ProductId} ({ProductName}): stock {StockBefore} -> {StockAfter}", p.Id, p.Name, before, p.Available);
        }

        public void HandleSeasonalProduct(Product p)
        {
            DateTime today = DateTime.Today;
            if (today.AddDays(p.LeadTime) > p.SeasonEndDate?.Date)
            {
                // Unavailable: the restock would come after the season. Only the customer is told.
                _ns.SendOutOfStockNotification(p.Name);
                _logger.LogInformation("Seasonal product {ProductId} ({ProductName}) unavailable: restock in {LeadTime} days would come after the season end {SeasonEnd:yyyy-MM-dd}; out-of-stock notification sent", p.Id, p.Name, p.LeadTime, p.SeasonEndDate);
            }
            else if (p.SeasonStartDate?.Date > today)
            {
                _ns.SendOutOfStockNotification(p.Name);
                _logger.LogInformation("Seasonal product {ProductId} ({ProductName}) unavailable: the season starts on {SeasonStart:yyyy-MM-dd}; out-of-stock notification sent", p.Id, p.Name, p.SeasonStartDate);
            }
            else
            {
                NotifyDelay(p.LeadTime, p);
            }
        }

        public void HandleExpiredProduct(Product p)
        {
            if (p.ExpiryDate is DateTime expiry && expiry.Date < DateTime.Today)
            {
                _ns.SendExpirationNotification(p.Name, expiry);
                _logger.LogInformation("Expirable product {ProductId} ({ProductName}) expired on {ExpiryDate:yyyy-MM-dd}; expiration notification sent", p.Id, p.Name, expiry);
            }
            else if (p.LeadTime > 0)
            {
                // Not expired, so only out of stock: same as a NORMAL product.
                NotifyDelay(p.LeadTime, p);
            }
            else
            {
                _logger.LogInformation("Expirable product {ProductId} ({ProductName}) is out of stock without lead time: nobody is notified", p.Id, p.Name);
            }
        }
    }
}
