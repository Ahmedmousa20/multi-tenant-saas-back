using Core.Models.Merchant;

namespace Services.Modules.Merchant.Notifications
{
    // Live notifications of a store's dashboard: a storefront order is pushed at once to every open
    // dashboard of the same store. Sent over SignalR by the API (WebApi.Hubs.SignalROrderNotifier, NotificationsHub).
    public interface IOrderNotifier
    {
        Task PublishAsync(int tenantId, OrderNotificationModel notification);
    }
}
