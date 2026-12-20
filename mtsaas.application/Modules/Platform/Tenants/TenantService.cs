using AutoMapper;
using Core.Constants;
using Core.Entities.Platform;
using Core.Exceptions;
using Core.FilterParamsModels.Platform;
using Core.Models.Auth;
using Core.Models.Platform;
using Infrastructure.Interfaces.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Services.Error;
using Services.Generic;
using Services.Helper;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace Services.Modules.Platform.Tenants
{
    public class TenantService : GenericService<Tenant, TenantModel, ITenantRepository, TenantFilterParams>, ITenantService
    {
        // A DNS label: lowercase letters, digits and hyphens, not starting or ending with a hyphen.
        private static readonly Regex SubdomainRegex = new Regex("^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.Compiled);
        // The subdomain is the store slug of the storefront address ({domain}/store/{slug}). Names of the site's own
        // routes and hosts are kept free, so they can never be confused with a store (now or if subdomains return).
        private static readonly string[] ReservedSubdomains =
        {
            "www", "api", "app", "mail", "admin", "login", "logout", "register", "signup", "account",
            "dashboard", "tenants", "store", "stores", "shop", "d", "p", "assets", "static", "uploads",
            "media", "cdn", "help", "support", "about", "terms", "privacy", "blog", "docs", "status",
            "unavailable", "404", "401", "healthcheck", "swagger"
        };

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAppClock _clock;
        private readonly string _platformSubdomain;

        public TenantService(
            ITenantRepository repository,
            IMapper mapper,
            UserManager<ApplicationUser> userManager,
            IAppClock clock,
            IConfiguration configuration) : base(repository, mapper)
        {
            _userManager = userManager;
            _clock = clock;
            _platformSubdomain = (configuration["Tenancy:PlatformSubdomain"] ?? "admin").Trim().ToLowerInvariant();
        }

        // Adding a tenant creates its record and its merchant login account together:
        // either both are saved or none of them.
        public override async Task<TenantModel> AddAsync(TenantModel dto)
        {
            try
            {
                if (dto == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                await ValidateEntityForCreation(dto);

                await _repository.BeginTransactionAsync();
                try
                {
                    var entity = ConvertToEntity(dto);
                    var createdEntity = await _repository.AddAsync(entity);

                    await CreateMerchantAccount(createdEntity.Id, dto.MerchantUserName!, dto.MerchantPassword!);

                    await _repository.CommitAsync();

                    return ConvertToDto(createdEntity);
                }
                catch
                {
                    await _repository.RollbackAsync();
                    throw;
                }
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }

        public async Task<TenantModel> SetStatusAsync(int id, bool isActive)
        {
            try
            {
                if (id <= 0)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);

                var entity = await _repository.GetByIdAsync(id);
                if (entity == null)
                    throw new NotFoundException(ErrorMessages.NotFound);

                entity.IsActive = isActive;

                _repository.Update(entity);
                await _repository.SaveChangesAsync();

                return ConvertToDto(entity);
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }

        #region Overrides

        protected override async Task ValidateEntityForCreation(TenantModel dto)
        {
            NormalizeAndValidateSubdomain(dto);

            var subdomain = dto.Subdomain;
            if (await _repository.AnyAsync(t => t.Subdomain == subdomain))
                throw new ConflictException(ErrorMessages.TenantSubdomainExists);

            if (string.IsNullOrWhiteSpace(dto.MerchantUserName) || string.IsNullOrWhiteSpace(dto.MerchantPassword))
                throw new BusinessValidationException(ErrorMessages.TenantMerchantCredentialsRequired);

            dto.MerchantUserName = dto.MerchantUserName.Trim();

            if (await _userManager.FindByNameAsync(dto.MerchantUserName) != null)
                throw new ConflictException(ErrorMessages.UserNameAlreadyExists);

            // Checked before anything is saved, with the same rules used when the account is created.
            foreach (var validator in _userManager.PasswordValidators)
            {
                var result = await validator.ValidateAsync(_userManager, new ApplicationUser(), dto.MerchantPassword);
                if (!result.Succeeded)
                    throw new BusinessValidationException(ErrorMessages.WeakPassword);
            }
        }

        protected override async Task ValidateEntityForUpdate(TenantModel dto, Tenant existingEntity)
        {
            NormalizeAndValidateSubdomain(dto);

            var subdomain = dto.Subdomain;
            var id = existingEntity.Id;
            if (subdomain != existingEntity.Subdomain
                && await _repository.AnyAsync(t => t.Subdomain == subdomain && t.Id != id))
                throw new ConflictException(ErrorMessages.TenantSubdomainExists);
        }

        protected override Expression<Func<Tenant, bool>>? BuildFilter(TenantFilterParams model)
        {
            var filter = base.BuildFilter(model);

            if (model?.IsOverdue == null)
                return filter;

            var today = _clock.Today;
            Expression<Func<Tenant, bool>> overdueFilter = model.IsOverdue.Value
                ? t => t.PaidUntil == null || t.PaidUntil < today
                : t => t.PaidUntil != null && t.PaidUntil >= today;

            return filter == null ? overdueFilter : filter.AndAlso(overdueFilter);
        }

        protected override TenantModel ConvertToDto(Tenant entity)
        {
            var dto = base.ConvertToDto(entity);
            dto.IsOverdue = entity.PaidUntil == null || entity.PaidUntil < _clock.Today;
            return dto;
        }

        protected override IEnumerable<TenantModel> ConvertToDto(IEnumerable<Tenant> entities)
        {
            if (entities == null)
                return Enumerable.Empty<TenantModel>();

            return entities.Select(entity => ConvertToDto(entity)).ToList();
        }

        #endregion

        #region Private Helper Methods

        private void NormalizeAndValidateSubdomain(TenantModel dto)
        {
            dto.BrandName = (dto.BrandName ?? string.Empty).Trim();
            dto.Subdomain = (dto.Subdomain ?? string.Empty).Trim().ToLowerInvariant();

            if (!SubdomainRegex.IsMatch(dto.Subdomain))
                throw new BusinessValidationException(ErrorMessages.TenantInvalidSubdomain);

            if (dto.Subdomain == _platformSubdomain || ReservedSubdomains.Contains(dto.Subdomain))
                throw new BusinessValidationException(ErrorMessages.TenantSubdomainReserved);
        }

        private async Task CreateMerchantAccount(int tenantId, string userName, string password)
        {
            var user = new ApplicationUser
            {
                UserName = userName,
                TenantId = tenantId,
                RoleId = RoleIds.Merchant,
                IsActive = true
            };

            var result = await _userManager.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new BusinessValidationException(MapIdentityError(result));

            var roleResult = await _userManager.AddToRoleAsync(user, RoleNames.Merchant);
            if (!roleResult.Succeeded)
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable);
        }

        private static string MapIdentityError(IdentityResult result)
        {
            var code = result.Errors.FirstOrDefault()?.Code ?? string.Empty;

            if (code == "DuplicateUserName") return ErrorMessages.UserNameAlreadyExists;
            if (code == "InvalidUserName") return ErrorMessages.InvalidUserName;
            if (code.StartsWith("Password", StringComparison.Ordinal)) return ErrorMessages.WeakPassword;

            return ErrorMessages.InvalidInput;
        }

        #endregion
    }
}
