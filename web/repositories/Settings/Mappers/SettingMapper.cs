using System.Linq.Expressions;
using web.Data.Models;
using web.Repositories.Settings.Dtos;

namespace web.Repositories.Settings.Mappers;

public static class SettingMapper
{
    public static readonly Expression<Func<Setting, SettingDto>> ToDtoExpression = x => new SettingDto
    {
        RegistrationOpen = x.RegistrationOpen,
        RegistrationChangedAt = x.RegistrationChangedAt
    };

    private static readonly Func<Setting, SettingDto> CompiledToDto = ToDtoExpression.Compile();

    public static SettingDto ToDto(this Setting entity) => CompiledToDto(entity);

    /// <summary>Standardværdierne, når rækken ikke findes: selvoprettelse er lukket.</summary>
    public static SettingDto Default() => new() { RegistrationOpen = false, RegistrationChangedAt = null };
}
