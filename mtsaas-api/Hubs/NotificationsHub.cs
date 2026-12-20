using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using WebApi.Roles;

namespace WebApi.Hubs
{
    // The live channel of the dashboard bell, for every account of a store (administrator and staff).
    // Each connection joins the group of its own store; only the server sends ("order" events, see SignalROrderNotifier).
    [Authorize(Roles = UserRoles.StoreUser)]
    public class NotificationsHub : Hub
    {
        // Under /api so the dev proxy, the rate limiter and the SPA fallback treat it like the rest of the API
        public const string Path = "/api/hubs/notifications";
        public const string OrderEvent = "order";

        public static string TenantGroup(int tenantId) => $"tenant:{tenantId}";

        public override async Task OnConnectedAsync()
        {
            // TenantAccessMiddleware already checked this request: a store account, on the admin host, of an active store
            if (!int.TryParse(Context.User?.FindFirst("tenant_id")?.Value, out var tenantId))
            {
                Context.Abort();
                return;
            }

            // SignalR takes the connection out of its groups by itself when it closes
            await Groups.AddToGroupAsync(Context.ConnectionId, TenantGroup(tenantId));
            await base.OnConnectedAsync();
        }
    }
}
