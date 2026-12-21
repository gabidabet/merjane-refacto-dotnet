using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    internal class ProcessOrderUseCase : IProcessOrderUseCase
    {
        private readonly IOrderService _orders;
        private readonly IProductService _productService;
        private readonly ILogger<ProcessOrderUseCase> _logger;

        public ProcessOrderUseCase(IOrderService orders, IProductService productService, ILogger<ProcessOrderUseCase> logger)
        {
            _orders = orders;
            _productService = productService;
            _logger = logger;
        }

        public long Execute(long orderId)
        {
            // NOTE: an unknown order id currently ends in a NullReferenceException (HTTP 500); pinned by tests.
            long started = Stopwatch.GetTimestamp();
            _logger.LogInformation("Processing order {OrderId}", orderId);
            Order order = _orders.GetWithItems(orderId)!;
            _logger.LogInformation("Order {OrderId} loaded with {ItemCount} products", order.Id, order.Items.Count);

            List<Product> sold = new();
            foreach (Product p in order.Items)
            {
                if (TryProcess(p))
                {
                    _logger.LogInformation("Product {ProductId} ({ProductName}, {ProductType}) is sellable (stock {Stock})", p.Id, p.Name, p.Type, p.Available);
                    sold.Add(p);
                }
                else
                {
                    _logger.LogInformation("Product {ProductId} ({ProductName}, {ProductType}) of order {OrderId} cannot be sold (stock {Stock})", p.Id, p.Name, p.Type, order.Id, p.Available);
                }
            }

            // Spec: stock is decremented at the end of the order, once every product has been handled.
            foreach (Product p in sold)
            {
                _productService.Sell(p);
            }

            _logger.LogInformation("Processed order {OrderId}: {SoldCount} of {ItemCount} products sold in {ElapsedMs} ms", order.Id, sold.Count, order.Items.Count, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            return order.Id;
        }

        /// <summary>Returns true when the product can be sold; otherwise the customer is notified as its type requires.</summary>
        private bool TryProcess(Product p)
        {
            switch (p.Type)
            {
                case ProductType.Normal:
                    return ProcessNormal(p);
                case ProductType.Seasonal:
                    return ProcessSeasonal(p);
                case ProductType.Expirable:
                    return ProcessExpirable(p);
                default:
                    return false;
            }
        }

        private bool ProcessNormal(Product p)
        {
            if (p.Available > 0)
            {
                return true;
            }

            if (p.LeadTime > 0)
            {
                _productService.NotifyDelay(p.LeadTime, p);
            }

            return false;
        }

        private bool ProcessSeasonal(Product p)
        {
            // The first and last day of the season belong to the season.
            DateTime today = DateTime.Today;
            if (today >= p.SeasonStartDate?.Date && today <= p.SeasonEndDate?.Date && p.Available > 0)
            {
                return true;
            }

            _productService.HandleSeasonalProduct(p);
            return false;
        }

        private bool ProcessExpirable(Product p)
        {
            // The expiry day itself is still valid: a product is unavailable once its expiry date has passed.
            if (p.Available > 0 && p.ExpiryDate?.Date >= DateTime.Today)
            {
                return true;
            }

            _productService.HandleExpiredProduct(p);
            return false;
        }
    }
}
