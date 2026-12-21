using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    internal class ProductService : IProductService
    {
        private readonly INotificationService _ns;
        private readonly IProductRepository _products;

        public ProductService(INotificationService ns, IProductRepository products)
        {
            _ns = ns;
            _products = products;
        }

        public void NotifyDelay(int leadTime, Product p)
        {
            p.LeadTime = leadTime;
            _products.Save(p);
            _ns.SendDelayNotification(leadTime, p.Name);
        }

        public void HandleSeasonalProduct(Product p)
        {
            DateTime today = DateTime.Today;
            if (today.AddDays(p.LeadTime) > p.SeasonEndDate?.Date)
            {
                _ns.SendOutOfStockNotification(p.Name);
                p.Available = 0;
                _products.Save(p);
            }
            else if (p.SeasonStartDate?.Date > today)
            {
                _ns.SendOutOfStockNotification(p.Name);
                _products.Save(p);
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
                p.Available = 0;
                _products.Save(p);
            }
            else if (p.LeadTime > 0)
            {
                // Not expired, so only out of stock: same as a NORMAL product.
                NotifyDelay(p.LeadTime, p);
            }
        }
    }
}
