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

            foreach (Product p in order.Items)
            {
                switch (p.Type)
                {
                    case ProductType.Normal:
                        ProcessNormal(p);
                        break;
                    case ProductType.Seasonal:
                        ProcessSeasonal(p);
                        break;
                    case ProductType.Expirable:
                        ProcessExpirable(p);
                        break;
                }
            }

            return order.Id;
        }

        private void ProcessNormal(Product p)
        {
            if (p.Available > 0)
            {
                Sell(p);
            }
            else if (p.LeadTime > 0)
            {
                _productService.NotifyDelay(p.LeadTime, p);
            }
        }

        private void ProcessSeasonal(Product p)
        {
            // The first and last day of the season belong to the season.
            DateTime today = DateTime.Today;
            if (today >= p.SeasonStartDate?.Date && today <= p.SeasonEndDate?.Date && p.Available > 0)
            {
                Sell(p);
            }
            else
            {
                _productService.HandleSeasonalProduct(p);
            }
        }

        private void ProcessExpirable(Product p)
        {
            // The expiry day itself is still valid: a product is unavailable once its expiry date has passed.
            if (p.Available > 0 && p.ExpiryDate?.Date >= DateTime.Today)
            {
                Sell(p);
            }
            else
            {
                _productService.HandleExpiredProduct(p);
            }
        }

        private void Sell(Product p)
        {
            p.Available -= 1;
            _products.Save(p);
        }
    }
}
