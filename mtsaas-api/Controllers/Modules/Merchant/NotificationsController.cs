using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.Orders;

namespace WebApi.Controllers.Modules.Merchant
{
    // The bell of the dashboard top bar, for every account of the store (administrator and staff).
    // New orders arrive live over SignalR (Hubs/NotificationsHub.cs); these calls give the count and the list.
    [Authorize(Roles = UserRoles.StoreUser)]
    [Route("api/notifications")]
    [ApiController]
    public class NotificationsController : ControllerBase
    {
        private readonly IOrderService _orderService;

        public NotificationsController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        // Orders still in the "new" status; with since, only those placed after it
        // (the moment this user last opened the bell)
        [HttpGet("new-orders-count")]
        public async Task<IActionResult> GetNewOrdersCount([FromQuery] DateTimeOffset? since)
            => Ok(ApiResponse<NewOrdersCountModel>.Success(new NewOrdersCountModel
            {
                Count = await _orderService.CountNewOrdersAsync(since?.UtcDateTime)
            }));

        // The bell panel: the latest orders still waiting in the "new" status, newest first
        [HttpGet("recent")]
        public async Task<IActionResult> GetRecent([FromQuery] int take = 10)
            => Ok(ApiResponse<List<OrderNotificationModel>>.Success(await _orderService.GetLatestNewOrdersAsync(take)));
    }
}
