namespace Refacto.DotNet.Controllers.Services
{
    /// <summary>Use case: apply the availability rules to every product of an order.</summary>
    public interface IProcessOrderUseCase
    {
        /// <returns>The id of the processed order.</returns>
        long Execute(long orderId);
    }
}
