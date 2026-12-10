using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Web.Services;

/// <summary>The colour theme the user picked.</summary>
public enum ThemeChoice
{
    /// <summary>Follow the browser/OS: light if it asks for light, otherwise dark.</summary>
    Auto,
    Dark,
    Light,
}

/// <summary>Reads and saves the theme in the settings table, so every device shows the same one.</summary>
public sealed class ThemeService(IRepository<Setting, string> settings)
{
    public const string SettingName = "ui.theme";

    public async Task<ThemeChoice> GetAsync(CancellationToken ct = default)
    {
        var setting = await settings.GetByIdAsync(SettingName, ct);
        return Enum.TryParse<ThemeChoice>(setting?.Value, ignoreCase: true, out var choice) ? choice : ThemeChoice.Auto;
    }

    public async Task SetAsync(ThemeChoice choice, CancellationToken ct = default)
    {
        var value = choice.ToString().ToLowerInvariant();
        var setting = await settings.GetByIdAsync(SettingName, ct);
        if (setting is null)
        {
            await settings.AddAsync(new Setting { Name = SettingName, Value = value }, ct);
        }
        else
        {
            setting.Value = value;
            await settings.UpdateAsync(setting, ct);
        }
    }
}
