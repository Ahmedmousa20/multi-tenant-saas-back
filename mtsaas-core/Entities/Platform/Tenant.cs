using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Platform
{
    [Table("tenants")]
    public class Tenant : TransactionEntityBase
    {
        [StringLength(150)]
        [Required]
        public string BrandName { get; set; } = string.Empty;

        [StringLength(63)]
        [Required]
        public string Subdomain { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        [Column(TypeName = "numeric(10,2)")]
        public decimal MonthlyFee { get; set; }

        public DateOnly? PaidUntil { get; set; }

        [StringLength(150)]
        public string? ContactName { get; set; }

        [StringLength(20)]
        public string? ContactPhone { get; set; }

        [StringLength(200)]
        public string? ContactEmail { get; set; }

        [StringLength(1000)]
        public string? Notes { get; set; }
    }
}
