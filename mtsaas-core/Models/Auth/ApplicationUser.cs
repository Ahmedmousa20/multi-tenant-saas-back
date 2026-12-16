using Core.Entities.Platform;
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Models.Auth
{
    public class ApplicationUser : IdentityUser
    {
        // Null for the platform owner, set for a merchant account.
        public int? TenantId { get; set; }

        [ForeignKey(nameof(TenantId))]
        public Tenant? Tenant { get; set; }

        public string? RoleId { get; set; }

        // The name shown in the staff list and the activity log. Null for accounts created before it existed.
        [StringLength(150)]
        public string? FullName { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastLoginDate { get; set; }

        // Changes whenever the user data shown in the front end changes (user name, role, ...).
        public string UserUpdateVersion { get; set; } = Guid.NewGuid().ToString();
    }
}
