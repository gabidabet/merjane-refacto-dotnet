using Microsoft.AspNetCore.Mvc;
using Refacto.Dotnet.Data.Entities;
using Refacto.DotNet.Controllers.Dtos.Product;
using Refacto.Dotnet.Data.Contracts;
using Refacto.DotNet.Controllers.Services;

namespace Refacto.DotNet.Controllers.Controllers
{
    [ApiController]
    [Route("orders")]
    public class OrdersController : ControllerBase
    {
        private readonly IProductService _ps;
        private readonly IOrderRepository _orders;
        private readonly IProductRepository _products;

        public OrdersController(IProductService ps, IOrderRepository orders, IProductRepository products)
        {
            _ps = ps;
            _orders = orders;
            _products = products;
        }

        [HttpPost("{orderId}/processOrder")]
        [ProducesResponseType(200)]
        public ActionResult<ProcessOrderResponse> ProcessOrder(long orderId)
        {
            Order? order = _orders.GetWithItems(orderId);
            Console.WriteLine(order);
            List<long> ids = new() { orderId };
            ICollection<Product>? products = order.Items;

            foreach (Product p in products)
            {
                if (p.Type == ProductType.Normal)
                {
                    if (p.Available > 0)
                    {
                        p.Available -= 1;
                        _products.Save(p);
                    }
                    else
                    {
                        int leadTime = p.LeadTime;
                        if (leadTime > 0)
                        {
                            _ps.NotifyDelay(leadTime, p);
                        }
                    }
                }
                else if (p.Type == ProductType.Seasonal)
                {
                    if (DateTime.Now.Date > p.SeasonStartDate && DateTime.Now.Date < p.SeasonEndDate && p.Available > 0)
                    {
                        p.Available -= 1;
                        _products.Save(p);
                    }
                    else
                    {
                        _ps.HandleSeasonalProduct(p);
                    }
                }
                else if (p.Type == ProductType.Expirable)
                {
                    if (p.Available > 0 && p.ExpiryDate > DateTime.Now.Date)
                    {
                        p.Available -= 1;
                        _products.Save(p);
                    }
                    else
                    {
                        _ps.HandleExpiredProduct(p);
                    }
                }
            }

            return new ProcessOrderResponse(order.Id);
        }
    }
}
