using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Repositories
{
    /// <summary>Port: read access to orders.</summary>
    public interface IOrderRepository
    {
        /// <returns>The order with its products, or null when it does not exist.</returns>
        Order? GetWithItems(long orderId);
    }
}
