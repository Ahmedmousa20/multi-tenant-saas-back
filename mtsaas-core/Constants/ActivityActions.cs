namespace Core.Constants;

// Stored in activity_logs.action and sent in the API as is.
public static class ActivityActions
{
    public const string Login = "login";
    public const string OrderCreated = "order_created";
    public const string OrderEdited = "order_edited";
    public const string OrderStatusChanged = "order_status_changed";
    public const string OrderDelivered = "order_delivered";
    public const string OrderCollectionChanged = "order_collection_changed";
    public const string OrderDeleted = "order_deleted";
    public const string ProductCreated = "product_created";
    public const string ProductEdited = "product_edited";
    public const string ProductArchived = "product_archived";
    public const string ProductRestored = "product_restored";
    public const string UserCreated = "user_created";
    public const string UserEdited = "user_edited";
    public const string UserActivated = "user_activated";
    public const string UserDeactivated = "user_deactivated";
    public const string UserDeleted = "user_deleted";
    public const string ShippingSettingsChanged = "shipping_settings_changed";

    public static readonly IReadOnlyList<string> All =
    [
        Login, OrderCreated, OrderEdited, OrderStatusChanged, OrderDelivered, OrderCollectionChanged, OrderDeleted,
        ProductCreated, ProductEdited, ProductArchived, ProductRestored,
        UserCreated, UserEdited, UserActivated, UserDeactivated, UserDeleted, ShippingSettingsChanged
    ];
}
