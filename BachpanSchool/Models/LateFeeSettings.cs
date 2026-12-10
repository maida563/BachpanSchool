using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace BachpanSchool.Models;

public class LateFeeSettings
{
    public bool IsEnabled { get; set; } = true;

    [Range(0, 1000000)]
    public decimal DefaultLateFeeAmount { get; set; } = 0m;

    [Range(0, 60)]
    public int GraceDays { get; set; } = 0;

    [StringLength(100)]
    public string Label { get; set; } = "Late Fee Extra Charge";
}

public static class LateFeeSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static string GetFilePath(string contentRootPath)
    {
        var dir = Path.Combine(contentRootPath, "App_Data");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "late-fee-settings.json");
    }

    private static string GetChargeLateFeesPath(string contentRootPath)
    {
        var dir = Path.Combine(contentRootPath, "App_Data");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "charge-late-fees.json");
    }

    public static LateFeeSettings Load(string contentRootPath)
    {
        try
        {
            var path = GetFilePath(contentRootPath);
            if (!File.Exists(path))
            {
                return new LateFeeSettings();
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<LateFeeSettings>(json) ?? new LateFeeSettings();
        }
        catch
        {
            return new LateFeeSettings();
        }
    }

    public static void Save(string contentRootPath, LateFeeSettings settings)
    {
        var path = GetFilePath(contentRootPath);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(path, json);
    }

    public static Dictionary<long, decimal> LoadChargeLateFees(string contentRootPath)
    {
        try
        {
            var path = GetChargeLateFeesPath(contentRootPath);
            if (!File.Exists(path))
            {
                return new Dictionary<long, decimal>();
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<Dictionary<long, decimal>>(json) ?? new Dictionary<long, decimal>();
        }
        catch
        {
            return new Dictionary<long, decimal>();
        }
    }

    public static void SaveChargeLateFees(string contentRootPath, IEnumerable<(long ChargeId, decimal LateFee)> entries)
    {
        var map = LoadChargeLateFees(contentRootPath);
        bool changed = false;
        foreach (var (chargeId, lateFee) in entries)
        {
            if (chargeId > 0 && lateFee > 0)
            {
                map[chargeId] = decimal.Round(lateFee, 2, MidpointRounding.AwayFromZero);
                changed = true;
            }
        }

        if (changed)
        {
            var path = GetChargeLateFeesPath(contentRootPath);
            File.WriteAllText(path, JsonSerializer.Serialize(map, JsonOptions));
        }
    }
}
