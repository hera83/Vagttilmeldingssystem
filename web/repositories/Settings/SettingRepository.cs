using Microsoft.EntityFrameworkCore;
using web.Data;
using web.Data.Models;
using web.Repositories.Settings.Dtos;
using web.Repositories.Settings.Interfaces;
using web.Repositories.Settings.Mappers;

namespace web.Repositories.Settings;

public class SettingRepository(WebDbContext dbContext) : ISettingRepository
{
    /// <summary>Id'et på den eneste række i Settings.</summary>
    public static readonly Guid SettingsId = new("00000000-0000-0000-0000-000000000001");

    public async Task<SettingDto> GetAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Settings.AsNoTracking()
            .Where(x => x.Id == SettingsId)
            .Select(SettingMapper.ToDtoExpression)
            .FirstOrDefaultAsync(cancellationToken)
        ?? SettingMapper.Default();

    public async Task<SettingDto> SetRegistrationOpenAsync(bool open, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Settings.FirstOrDefaultAsync(x => x.Id == SettingsId, cancellationToken);
        if (entity is null)
        {
            entity = new Setting { Id = SettingsId };
            dbContext.Settings.Add(entity);
        }

        if (entity.RegistrationOpen != open || entity.RegistrationChangedAt is null)
        {
            entity.RegistrationOpen = open;
            entity.RegistrationChangedAt = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return entity.ToDto();
    }
}
