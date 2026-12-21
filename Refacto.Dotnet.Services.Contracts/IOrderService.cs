using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Services.Contracts
{
    /// <summary>Port: access to orders. Hides the order repository from the use cases.</summary>
    public interface IOrderService
    {
        /// <returns>The order with its products, or null when it does not exist.</returns>
        Order? GetWithItems(long orderId);
    }
}
