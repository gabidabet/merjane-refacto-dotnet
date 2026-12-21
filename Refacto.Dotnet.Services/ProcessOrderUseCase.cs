using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    internal class ProcessOrderUseCase : IProcessOrderUseCase
    {
        private readonly IOrderRepository _orders;
        private readonly IProductRepository _products;
        private readonly IProductService _productService;

        public ProcessOrderUseCase(IOrderRepository orders, IProductRepository products, IProductService productService)
        {
            _orders = orders;
            _products = products;
            _productService = productService;
        }

        public long Execute(long orderId)
        {
            // NOTE: an unknown order id currently ends in a NullReferenceException (HTTP 500); pinned by tests.
            Order order = _orders.GetWithItems(orderId)!;

            List<Product> sold = new();
            foreach (Product p in order.Items)
            {
                if (TryProcess(p))
                {
                    sold.Add(p);
                }
            }

            // Spec: stock is decremented at the end of the order, once every product has been handled.
            foreach (Product p in sold)
            {
                Sell(p);
            }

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

        private void Sell(Product p)
        {
            p.Available -= 1;
            _products.Save(p);
        }
    }
}
