using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    internal class OrderService : IOrderService
    {
        private readonly IOrderRepository _orders;

        public OrderService(IOrderRepository orders)
        {
            _orders = orders;
        }

        public Order? GetWithItems(long orderId) => _orders.GetWithItems(orderId);
    }
}
