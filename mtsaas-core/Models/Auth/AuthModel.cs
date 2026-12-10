namespace Core.Models.Auth
{
    public class AuthModel
    {
        public bool IsAuthenticated { get; set; } = false;
        public string? UserName { get; set; }
        public string? RoleName { get; set; }
        public int? TenantId { get; set; }
        public string? BrandName { get; set; }
    }
}
