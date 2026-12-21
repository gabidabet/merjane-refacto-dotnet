using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Data.Contracts;

namespace Refacto.Dotnet.Data.Memory
{
    internal class EfOrderRepository : IOrderRepository
    {
        private readonly AppDbContext _ctx;
        private readonly ILogger<EfOrderRepository> _logger;

        public EfOrderRepository(AppDbContext ctx, ILogger<EfOrderRepository> logger)
        {
            _ctx = ctx;
            _logger = logger;
        }

        public Order? GetWithItems(long orderId)
        {
            long started = Stopwatch.GetTimestamp();
            Order? order = _ctx.Orders
                .Include(order => order.Items)
                .SingleOrDefault(order => order.Id == orderId);
            _logger.LogInformation("Loaded order {OrderId} (found: {Found}, {ItemCount} products) in {ElapsedMs} ms", orderId, order is not null, order?.Items.Count ?? 0, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            return order;
        }
    }
}
