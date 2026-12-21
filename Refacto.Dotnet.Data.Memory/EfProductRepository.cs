using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Data.Contracts;

namespace Refacto.Dotnet.Data.Memory
{
    internal class EfProductRepository : IProductRepository
    {
        private readonly AppDbContext _ctx;
        private readonly ILogger<EfProductRepository> _logger;

        public EfProductRepository(AppDbContext ctx, ILogger<EfProductRepository> logger)
        {
            _ctx = ctx;
            _logger = logger;
        }

        public void Save(Product product)
        {
            long started = Stopwatch.GetTimestamp();

            // A tracked product already carries its changes; only a detached one must be attached.
            if (_ctx.Entry(product).State == EntityState.Detached)
            {
                _ctx.Entry(product).State = EntityState.Modified;
            }

            int written = _ctx.SaveChanges();
            _logger.LogInformation("Saved product {ProductId}: {WrittenEntries} entries written in {ElapsedMs} ms", product.Id, written, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
