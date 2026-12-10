using System.ComponentModel.DataAnnotations;

namespace Core.Models.Platform
{
    public class TenantModel : TransactionEntityBaseModel
    {
        [StringLength(150)]
        [Required]
        public string BrandName { get; set; } = string.Empty;

        [StringLength(63)]
        [Required]
        public string Subdomain { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        [Range(0, 9999999)]
        public decimal MonthlyFee { get; set; }

        public DateOnly? PaidUntil { get; set; }

        [StringLength(150)]
        public string? ContactName { get; set; }

        [StringLength(20)]
        public string? ContactPhone { get; set; }

        [StringLength(200)]
        [EmailAddress]
        public string? ContactEmail { get; set; }

        [StringLength(1000)]
        public string? Notes { get; set; }

        // Read only: the subscription was not paid for the current period (paid_until is empty or in the past).
        public bool IsOverdue { get; set; }

        // Only used when the tenant is created: the login account of the merchant. Never returned.
        [StringLength(50, MinimumLength = 3)]
        public string? MerchantUserName { get; set; }

        [StringLength(50, MinimumLength = 8)]
        public string? MerchantPassword { get; set; }
    }

    public class TenantStatusModel
    {
        public bool IsActive { get; set; }
    }
}
