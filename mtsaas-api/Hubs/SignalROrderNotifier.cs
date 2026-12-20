using Core.Models.Merchant;
using Microsoft.AspNetCore.SignalR;
using Services.Modules.Merchant.Notifications;

namespace WebApi.Hubs
{
    // Sends a storefront order to every open dashboard of the same store
    public sealed class SignalROrderNotifier : IOrderNotifier
    {
        private readonly IHubContext<NotificationsHub> _hub;
        private readonly ILogger<SignalROrderNotifier> _logger;

        public SignalROrderNotifier(IHubContext<NotificationsHub> hub, ILogger<SignalROrderNotifier> logger)
        {
            _hub = hub;
            _logger = logger;
        }

        public async Task PublishAsync(int tenantId, OrderNotificationModel notification)
        {
            try
            {
                await _hub.Clients.Group(NotificationsHub.TenantGroup(tenantId)).SendAsync(NotificationsHub.OrderEvent, notification);
            }
            catch (Exception ex)
            {
                // The order is saved either way: the bell still finds it with new-orders-count
                _logger.LogWarning(ex, "Order notification {OrderId} of tenant {TenantId} not sent", notification.OrderId, tenantId);
            }
        }
    }
}
