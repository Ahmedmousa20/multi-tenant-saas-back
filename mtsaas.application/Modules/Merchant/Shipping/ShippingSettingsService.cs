using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.Merchant;
using Infrastructure.Interfaces;
using Services.Error;
using Services.Modules.Merchant.ActivityLogs;

namespace Services.Modules.Merchant.Shipping;

public interface IShippingSettingsService
{
    Task<ShippingSettingsModel> GetAsync();
    Task<ShippingSettingsModel> SaveFeesAsync(ShippingFeesWriteModel model);
    Task<ShippingSettingsModel> SaveScheduleAsync(ShippingScheduleWriteModel model);

    // The carrier fee for one governorate: its own fee, else the default fee.
    Task<decimal> GetFeeAsync(string? governorate);
}

public class ShippingSettingsService : IShippingSettingsService
{
    // Used until the store saves its own default fee (the value the order form used before this page existed).
    public const decimal InitialDefaultFee = 60m;
    private const decimal MaxFee = 99_999_999.99m;

    private readonly IGenericRepository<ShippingSettings> _settingsRepository;
    private readonly IGenericRepository<ShippingGovernorateFee> _feeRepository;
    private readonly IGenericRepository<ShippingScheduleEntry> _scheduleRepository;
    private readonly IActivityLogService _activityLog;

    public ShippingSettingsService(
        IGenericRepository<ShippingSettings> settingsRepository,
        IGenericRepository<ShippingGovernorateFee> feeRepository,
        IGenericRepository<ShippingScheduleEntry> scheduleRepository,
        IActivityLogService activityLog)
    {
        _settingsRepository = settingsRepository;
        _feeRepository = feeRepository;
        _scheduleRepository = scheduleRepository;
        _activityLog = activityLog;
    }

    public async Task<ShippingSettingsModel> GetAsync()
    {
        var settings = (await _settingsRepository.GetAllAsync()).FirstOrDefault();
        var fees = await _feeRepository.GetAllAsync();
        var entries = await _scheduleRepository.GetAllAsync();

        return new ShippingSettingsModel
        {
            DefaultFee = settings?.DefaultFee ?? InitialDefaultFee,
            FreeShippingForCustomers = settings?.FreeShippingForCustomers ?? false,
            Fees = fees
                .OrderBy(fee => IndexOf(fee.Governorate))
                .Select(fee => new ShippingGovernorateFeeModel { Governorate = fee.Governorate, Fee = fee.Fee })
                .ToList(),
            Schedule = Enumerable.Range(0, 7)
                .Select(day => new ShippingScheduleDayModel
                {
                    Weekday = day,
                    Governorates = entries
                        .Where(entry => (int)entry.Weekday == day)
                        .Select(entry => entry.Governorate)
                        .OrderBy(IndexOf)
                        .ToList()
                })
                .ToList()
        };
    }

    public async Task<ShippingSettingsModel> SaveFeesAsync(ShippingFeesWriteModel model)
    {
        if (model?.Fees is null)
            throw InvalidInput();

        var defaultFee = ValidateFee(model.DefaultFee);
        var requested = new Dictionary<string, decimal>();
        foreach (var fee in model.Fees)
        {
            var governorate = fee?.Governorate?.Trim() ?? string.Empty;
            if (!EgyptGovernorates.All.Contains(governorate) || !requested.TryAdd(governorate, ValidateFee(fee!.Fee)))
                throw new BusinessValidationException(ErrorMessages.OrderInvalidGovernorate);
        }

        var settings = (await _settingsRepository.GetAllAsync()).FirstOrDefault();
        if (settings is null)
            await _settingsRepository.AddAsync(new ShippingSettings { DefaultFee = defaultFee, FreeShippingForCustomers = model.FreeShippingForCustomers });
        else
        {
            settings.DefaultFee = defaultFee;
            settings.FreeShippingForCustomers = model.FreeShippingForCustomers;
        }

        var existing = (await _feeRepository.GetAllAsync()).ToDictionary(fee => fee.Governorate);
        foreach (var (governorate, row) in existing)
        {
            if (requested.TryGetValue(governorate, out var amount))
                row.Fee = amount;
            else
                _feeRepository.Remove(row);
        }

        foreach (var (governorate, amount) in requested.Where(pair => !existing.ContainsKey(pair.Key)))
            await _feeRepository.AddAsync(new ShippingGovernorateFee { Governorate = governorate, Fee = amount });

        await _feeRepository.SaveChangesAsync();
        await _activityLog.LogAsync(ActivityActions.ShippingSettingsChanged, subject: "fees");
        return await GetAsync();
    }

    public async Task<ShippingSettingsModel> SaveScheduleAsync(ShippingScheduleWriteModel model)
    {
        if (model?.Schedule is null)
            throw InvalidInput();

        var requested = new HashSet<(DayOfWeek Day, string Governorate)>();
        foreach (var day in model.Schedule)
        {
            if (day is null || day.Weekday is < 0 or > 6 || day.Governorates is null)
                throw InvalidInput();

            foreach (var name in day.Governorates)
            {
                var governorate = name?.Trim() ?? string.Empty;
                if (!EgyptGovernorates.All.Contains(governorate))
                    throw new BusinessValidationException(ErrorMessages.OrderInvalidGovernorate);
                requested.Add(((DayOfWeek)day.Weekday, governorate));
            }
        }

        var existing = await _scheduleRepository.GetAllAsync();
        foreach (var entry in existing.Where(entry => !requested.Remove((entry.Weekday, entry.Governorate))))
            _scheduleRepository.Remove(entry);

        foreach (var (day, governorate) in requested)
            await _scheduleRepository.AddAsync(new ShippingScheduleEntry { Weekday = day, Governorate = governorate });

        await _scheduleRepository.SaveChangesAsync();
        await _activityLog.LogAsync(ActivityActions.ShippingSettingsChanged, subject: "schedule");
        return await GetAsync();
    }

    public async Task<decimal> GetFeeAsync(string? governorate)
    {
        governorate = governorate?.Trim();
        if (!string.IsNullOrEmpty(governorate))
        {
            var fee = (await _feeRepository.FindByCondition(row => row.Governorate == governorate)).FirstOrDefault();
            if (fee is not null)
                return fee.Fee;
        }

        var settings = (await _settingsRepository.GetAllAsync()).FirstOrDefault();
        return settings?.DefaultFee ?? InitialDefaultFee;
    }

    private static int IndexOf(string governorate)
    {
        var index = EgyptGovernorates.All.ToList().IndexOf(governorate);
        return index < 0 ? int.MaxValue : index;
    }

    private static decimal ValidateFee(decimal fee)
    {
        if (fee < 0 || fee > MaxFee || decimal.Round(fee, 2) != fee)
            throw InvalidInput();
        return fee;
    }

    private static BusinessValidationException InvalidInput() => new(ErrorMessages.InvalidInput);
}
