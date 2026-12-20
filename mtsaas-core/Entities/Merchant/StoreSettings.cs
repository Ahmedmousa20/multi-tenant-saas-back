using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant;

// One row per store: how the storefront looks. Created the first time the merchant changes something.
[Table("store_settings")]
public class StoreSettings : TenantEntityBase
{
    // The cover image of the storefront home page; null = the default cover (brand colour + product photos)
    [StringLength(100)]
    public string? HeroImageFileName { get; set; }
}
