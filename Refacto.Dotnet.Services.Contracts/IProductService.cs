using Refacto.Dotnet.Data.Entities;

namespace Refacto.DotNet.Controllers.Services
{
    /// <summary>Port: product stock / lead-time / expiry rules applied while processing an order.</summary>
    public interface IProductService
    {
        void NotifyDelay(int leadTime, Product p);

        void HandleSeasonalProduct(Product p);

        void HandleExpiredProduct(Product p);
    }
}
