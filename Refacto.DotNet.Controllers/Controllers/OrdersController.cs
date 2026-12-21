using Microsoft.AspNetCore.Mvc;
using Refacto.Dotnet.Services.Contracts;
using Refacto.DotNet.Controllers.Dtos.Product;

namespace Refacto.DotNet.Controllers.Controllers
{
    [ApiController]
    [Route("orders")]
    public class OrdersController : ControllerBase
    {
        private readonly IProcessOrderUseCase _processOrder;

        public OrdersController(IProcessOrderUseCase processOrder)
        {
            _processOrder = processOrder;
        }

        [HttpPost("{orderId}/processOrder")]
        [ProducesResponseType(200)]
        public ActionResult<ProcessOrderResponse> ProcessOrder(long orderId) => new ProcessOrderResponse(_processOrder.Execute(orderId));
    }
}
