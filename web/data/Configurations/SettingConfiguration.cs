using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using web.Data.Models;

namespace web.Data.Configurations;

public class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        // Én række med fast id (SettingRepository.SettingsId). Ingen strenge eller indeks.
        // RegistrationOpen er false (lukket), indtil en administrator åbner for selvoprettelse.
        builder.HasKey(x => x.Id);
    }
}
