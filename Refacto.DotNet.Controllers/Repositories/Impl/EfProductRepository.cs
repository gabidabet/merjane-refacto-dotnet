using Microsoft.EntityFrameworkCore;
using Refacto.DotNet.Controllers.Database.Context;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Data.Contracts;

namespace Refacto.DotNet.Controllers.Repositories.Impl
{
    public class EfProductRepository : IProductRepository
    {
        private readonly AppDbContext _ctx;

        public EfProductRepository(AppDbContext ctx) => _ctx = ctx;

        public void Save(Product product)
        {
            // A tracked product already carries its changes; only a detached one must be attached.
            if (_ctx.Entry(product).State == EntityState.Detached)
            {
                _ctx.Entry(product).State = EntityState.Modified;
            }

            _ = _ctx.SaveChanges();
        }
    }
}
