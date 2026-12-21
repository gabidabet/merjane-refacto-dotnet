using Microsoft.Extensions.Logging;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    internal class OrderService : IOrderService
    {
        private readonly IOrderRepository _orders;
        private readonly ILogger<OrderService> _logger;

        public OrderService(IOrderRepository orders, ILogger<OrderService> logger)
        {
            _orders = orders;
            _logger = logger;
        }

        public Order? GetWithItems(long orderId)
        {
            Order? order = _orders.GetWithItems(orderId);
            if (order is null)
            {
                _logger.LogWarning("Order {OrderId} was not found", orderId);
            }

            return order;
        }
    }
}
