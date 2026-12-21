using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Repositories
{
    /// <summary>Port: persistence of product changes.</summary>
    public interface IProductRepository
    {
        void Save(Product product);
    }
}
