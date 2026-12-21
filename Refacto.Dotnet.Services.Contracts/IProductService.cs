using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Services.Contracts
{
    /// <summary>Port: product stock / lead-time / expiry rules applied while processing an order.</summary>
    public interface IProductService
    {
        void NotifyDelay(int leadTime, Product p);

        void HandleSeasonalProduct(Product p);

        void HandleExpiredProduct(Product p);

        /// <summary>Sells one unit: decrements the available stock and persists it.</summary>
        void Sell(Product p);
    }
}
