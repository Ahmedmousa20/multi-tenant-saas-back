namespace Core.Models.Merchant;

public class ShippingSettingsModel
{
    public decimal DefaultFee { get; set; }

    // Storefront customers pay no shipping
    public bool FreeShippingForCustomers { get; set; }

    // Only the governorates that have their own fee.
    public List<ShippingGovernorateFeeModel> Fees { get; set; } = [];

    // Seven entries, 0 = Sunday ... 6 = Saturday.
    public List<ShippingScheduleDayModel> Schedule { get; set; } = [];
}

public class ShippingGovernorateFeeModel
{
    public string Governorate { get; set; } = string.Empty;
    public decimal Fee { get; set; }
}

public class ShippingScheduleDayModel
{
    public int Weekday { get; set; }
    public List<string> Governorates { get; set; } = [];
}

public class ShippingFeesWriteModel
{
    public decimal DefaultFee { get; set; }
    public bool FreeShippingForCustomers { get; set; }
    public List<ShippingGovernorateFeeModel> Fees { get; set; } = [];
}

public class ShippingScheduleWriteModel
{
    public List<ShippingScheduleDayModel> Schedule { get; set; } = [];
}
