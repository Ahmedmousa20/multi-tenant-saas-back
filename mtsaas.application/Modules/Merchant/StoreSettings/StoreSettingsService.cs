using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.FileUpload;
using Core.Models.Merchant;
using Core.Tenancy;
using Infrastructure.Interfaces;
using Services.Error;
using Services.FileUpload;
using SixLabors.ImageSharp;

namespace Services.Modules.Merchant.StoreSettings;

public interface IStoreSettingsService
{
    Task<StoreSettingsModel> GetAsync();
    Task<StoreSettingsModel> SetHeroImageAsync(FileUploadModel model);
    Task<StoreSettingsModel> RemoveHeroImageAsync();

    // For the storefront: the address of the cover image, or null for the default cover
    Task<string?> GetHeroImageUrlAsync();
}

public class StoreSettingsService : IStoreSettingsService
{
    // The cover spot is wide: about 8:3 (1600 × 600). Smaller or differently shaped pictures are refused,
    // because the storefront would have to stretch or crop them a lot.
    public const int HeroMinWidth = 1200;
    public const int HeroMinHeight = 450;
    public const int HeroRecommendedWidth = 1600;
    public const int HeroRecommendedHeight = 600;
    private const double HeroMinRatio = 2.35;
    private const double HeroMaxRatio = 3.0;

    private readonly IGenericRepository<Core.Entities.Merchant.StoreSettings> _repository;
    private readonly IFileUploadService _fileUploadService;
    private readonly ITenantContext _tenantContext;

    public StoreSettingsService(
        IGenericRepository<Core.Entities.Merchant.StoreSettings> repository,
        IFileUploadService fileUploadService,
        ITenantContext tenantContext)
    {
        _repository = repository;
        _fileUploadService = fileUploadService;
        _tenantContext = tenantContext;
    }

    public async Task<StoreSettingsModel> GetAsync()
    {
        return new StoreSettingsModel
        {
            HeroImageUrl = await GetHeroImageUrlAsync(),
            HeroMinWidth = HeroMinWidth,
            HeroMinHeight = HeroMinHeight,
            HeroRecommendedWidth = HeroRecommendedWidth,
            HeroRecommendedHeight = HeroRecommendedHeight,
        };
    }

    public async Task<string?> GetHeroImageUrlAsync()
    {
        var settings = (await _repository.GetAllAsync()).FirstOrDefault();
        return settings?.HeroImageFileName is string fileName && _tenantContext.TenantId is int tenantId
            ? UploadPaths.GetUrl(tenantId, fileName)
            : null;
    }

    public async Task<StoreSettingsModel> SetHeroImageAsync(FileUploadModel model)
    {
        if (model == null || string.IsNullOrWhiteSpace(model.Stream) || (model.MimeType ?? string.Empty).Contains("video"))
            throw new BusinessValidationException(ErrorMessages.StoreHeroInvalid);

        EnsureHeroSize(model.Stream);

        // Saved like every other image (WebP, at most the configured size)
        var uploaded = await _fileUploadService.Upload(model);

        var settings = (await _repository.GetAllAsync()).FirstOrDefault();
        var oldFile = settings?.HeroImageFileName;
        if (settings is null)
            await _repository.AddAsync(new Core.Entities.Merchant.StoreSettings { HeroImageFileName = uploaded.FileName });
        else
        {
            settings.HeroImageFileName = uploaded.FileName;
            _repository.Update(settings);
        }
        await _repository.SaveChangesAsync();

        if (oldFile != null)
            await _fileUploadService.Remove(oldFile);

        return await GetAsync();
    }

    public async Task<StoreSettingsModel> RemoveHeroImageAsync()
    {
        var settings = (await _repository.GetAllAsync()).FirstOrDefault();
        var oldFile = settings?.HeroImageFileName;
        if (settings != null && oldFile != null)
        {
            settings.HeroImageFileName = null;
            _repository.Update(settings);
            await _repository.SaveChangesAsync();
            await _fileUploadService.Remove(oldFile);
        }

        return await GetAsync();
    }

    // Reads only the picture's header: width and height, without decoding the whole image
    private static void EnsureHeroSize(string stream)
    {
        var base64 = stream.Trim();
        var comma = base64.IndexOf(',');
        if (base64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0)
            base64 = base64[(comma + 1)..];

        ImageInfo info;
        try
        {
            info = Image.Identify(Convert.FromBase64String(base64));
        }
        catch (Exception)
        {
            throw new BusinessValidationException(ErrorMessages.StoreHeroInvalid);
        }

        var ratio = (double)info.Width / info.Height;
        if (info.Width < HeroMinWidth || info.Height < HeroMinHeight || ratio < HeroMinRatio || ratio > HeroMaxRatio)
            throw new BusinessValidationException(ErrorMessages.StoreHeroInvalid);
    }
}
