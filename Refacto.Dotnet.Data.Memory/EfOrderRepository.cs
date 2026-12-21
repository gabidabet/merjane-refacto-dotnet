using Microsoft.EntityFrameworkCore;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Data.Contracts;

namespace Refacto.Dotnet.Data.Memory
{
    internal class EfOrderRepository : IOrderRepository
    {
        private readonly AppDbContext _ctx;

        public EfOrderRepository(AppDbContext ctx) => _ctx = ctx;

        public Order? GetWithItems(long orderId) =>
            _ctx.Orders
                .Include(o => o.Items)
                .SingleOrDefault(o => o.Id == orderId);
    }
}
