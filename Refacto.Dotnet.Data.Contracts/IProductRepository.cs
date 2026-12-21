using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Data.Contracts
{
    /// <summary>Port: persistence of product changes.</summary>
    public interface IProductRepository
    {
        void Save(Product product);
    }
}
