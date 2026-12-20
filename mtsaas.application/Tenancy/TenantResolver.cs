using Infrastructure.Interfaces.Platform;
using Infrastructure.Tenancy;
using Microsoft.Extensions.Configuration;

namespace Services.Tenancy
{
    // Storefronts are path based: {BaseDomain}/store/{slug} (also www.{BaseDomain} and the admin host).
    // The slug reaches the API in the address (/store/{slug}/...) or in the "X-Store" header of the storefront calls.
    //
    // {PlatformSubdomain}.{BaseDomain}, no store slug -> platform owner area (merchants and staff sign in here too:
    //                                                    their store comes from their account, UseUserTenantAsync)
    // {slug}.{BaseDomain}                              -> that tenant, only when "Tenancy:SubdomainStorefronts" is true
    // anything else                                    -> unknown host
    //
    // The slug is stored in Tenant.Subdomain, so a subdomain (or later a custom domain) can serve the same store
    // without a data change: add the new source here and nothing else in the API needs to know.
    public class TenantResolver : ITenantResolver
    {
        private readonly ITenantRepository _tenantRepository;
        private readonly TenantContext _tenantContext;
        private readonly string _baseDomain;
        private readonly string _platformSubdomain;
        private readonly bool _subdomainStorefronts;

        public TenantResolver(ITenantRepository tenantRepository, TenantContext tenantContext, IConfiguration configuration)
        {
            _tenantRepository = tenantRepository;
            _tenantContext = tenantContext;
            _baseDomain = (configuration["Tenancy:BaseDomain"] ?? string.Empty).Trim().ToLowerInvariant();
            _platformSubdomain = (configuration["Tenancy:PlatformSubdomain"] ?? "admin").Trim().ToLowerInvariant();
            _subdomainStorefronts = string.Equals(configuration["Tenancy:SubdomainStorefronts"], "true", StringComparison.OrdinalIgnoreCase);
        }

        public async Task ResolveAsync(string host, string? storeSlug)
        {
            _tenantContext.SetUnknown();

            if (!TryGetHostLabel(host, out var hostLabel))
                return;

            // 1) A store named by the path or the header: the storefront of that store, on any host of ours
            if (!string.IsNullOrWhiteSpace(storeSlug))
            {
                await UseStoreAsync(storeSlug);
                return;
            }

            // 2) The host itself
            if (hostLabel == _platformSubdomain)
            {
                _tenantContext.SetPlatform();
                return;
            }

            if (_subdomainStorefronts && hostLabel.Length > 0 && hostLabel != "www")
                await UseStoreAsync(hostLabel);
        }

        public async Task<bool> UseUserTenantAsync(int tenantId)
        {
            var tenant = await _tenantRepository.GetByIdAsync(tenantId);
            if (tenant == null)
                return false;

            _tenantContext.SetUserTenant(tenant.Id, tenant.Subdomain, tenant.BrandName, tenant.IsActive);
            return true;
        }

        #region Private Helper Methods

        private async Task UseStoreAsync(string slug)
        {
            slug = slug.Trim().ToLowerInvariant();
            if (slug.Length == 0 || slug.Length > 63)
                return;

            var tenant = await _tenantRepository.GetBySubdomainAsync(slug);
            if (tenant == null)
                return;

            _tenantContext.SetTenant(tenant.Id, tenant.Subdomain, tenant.BrandName, tenant.IsActive);
        }

        // True for the hosts this deployment serves: {BaseDomain} itself (label "") or one label under it.
        private bool TryGetHostLabel(string host, out string label)
        {
            label = string.Empty;

            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(_baseDomain))
                return false;

            host = host.Trim().TrimEnd('.').ToLowerInvariant();

            if (host == _baseDomain)
                return true;

            var suffix = "." + _baseDomain;
            if (!host.EndsWith(suffix, StringComparison.Ordinal))
                return false;

            label = host[..^suffix.Length];
            return label.Length > 0 && !label.Contains('.');
        }

        #endregion
    }
}
