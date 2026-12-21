using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Data.Contracts
{
    /// <summary>Port: read access to orders.</summary>
    public interface IOrderRepository
    {
        /// <returns>The order with its products, or null when it does not exist.</returns>
        Order? GetWithItems(long orderId);
    }
}
