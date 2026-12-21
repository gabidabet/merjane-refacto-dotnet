using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Services.Contracts
{
    /// <summary>Port: product stock / lead-time / expiry rules applied while processing an order.</summary>
    public interface IProductService
    {
        void NotifyDelay(int leadTime, Product product);

        void HandleSeasonalProduct(Product product);

        void HandleExpiredProduct(Product product);

        /// <summary>Sells one unit: decrements the available stock and persists it.</summary>
        void Sell(Product product);
    }
}
