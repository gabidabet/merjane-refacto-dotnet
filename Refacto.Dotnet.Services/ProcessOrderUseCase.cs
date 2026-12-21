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
            foreach (Product product in order.Items)
            {
                if (TryProcess(product))
                {
                    _logger.LogInformation("Product {ProductId} ({ProductName}, {ProductType}) is sellable (stock {Stock})", product.Id, product.Name, product.Type, product.Available);
                    sold.Add(product);
                }
                else
                {
                    _logger.LogInformation("Product {ProductId} ({ProductName}, {ProductType}) of order {OrderId} cannot be sold (stock {Stock})", product.Id, product.Name, product.Type, order.Id, product.Available);
                }
            }

            // Spec: stock is decremented at the end of the order, once every product has been handled.
            foreach (Product product in sold)
            {
                _productService.Sell(product);
            }

            _logger.LogInformation("Processed order {OrderId}: {SoldCount} of {ItemCount} products sold in {ElapsedMs} ms", order.Id, sold.Count, order.Items.Count, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            return order.Id;
        }

        /// <summary>Returns true when the product can be sold; otherwise the customer is notified as its type requires.</summary>
        private bool TryProcess(Product product)
        {
            switch (product.Type)
            {
                case ProductType.Normal:
                    return ProcessNormal(product);
                case ProductType.Seasonal:
                    return ProcessSeasonal(product);
                case ProductType.Expirable:
                    return ProcessExpirable(product);
                default:
                    return false;
            }
        }

        private bool ProcessNormal(Product product)
        {
            if (product.Available > 0)
            {
                return true;
            }

            if (product.LeadTime > 0)
            {
                _productService.NotifyDelay(product.LeadTime, product);
            }

            return false;
        }

        private bool ProcessSeasonal(Product product)
        {
            // The first and last day of the season belong to the season.
            DateTime today = DateTime.Today;
            if (today >= product.SeasonStartDate?.Date && today <= product.SeasonEndDate?.Date && product.Available > 0)
            {
                return true;
            }

            _productService.HandleSeasonalProduct(product);
            return false;
        }

        private bool ProcessExpirable(Product product)
        {
            // The expiry day itself is still valid: a product is unavailable once its expiry date has passed.
            if (product.Available > 0 && product.ExpiryDate?.Date >= DateTime.Today)
            {
                return true;
            }

            _productService.HandleExpiredProduct(product);
            return false;
        }
    }
}
