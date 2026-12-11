using System.Linq.Expressions;
using web.Data.Models;
using web.Repositories.Profiles.Dtos;

namespace web.Repositories.Profiles.Mappers;

public static class ProfileMapper
{
    /// <summary>
    /// Det ene sted, der afgør, om en profil er komplet: alle felter er udfyldt, brugeren er medlem af mindst én gruppe
    /// (step 24), og hver gruppe har barnets navn (step 27). Medlemskaberne slås op i samme forespørgsel. Kan oversættes til SQL.
    /// </summary>
    public static Expression<Func<Profile, bool>> IsCompleteExpression(IQueryable<GroupMember> groupMembers) => x =>
        x.FullName != "" && x.Address != "" && x.Phone != "" && x.ShirtSize != "" &&
        groupMembers.Any(m => m.UserId == x.UserId) &&
        !groupMembers.Any(m => m.UserId == x.UserId && m.ChildName == "");

    /// <summary>Projektion til <see cref="ProfileDto"/>. <c>IsComplete</c> bruger samme betingelse som <see cref="IsCompleteExpression"/>.</summary>
    public static Expression<Func<Profile, ProfileDto>> ToDtoExpression(IQueryable<GroupMember> groupMembers) => x => new ProfileDto
    {
        UserId = x.UserId,
        FullName = x.FullName,
        Address = x.Address,
        Phone = x.Phone,
        ShirtSize = x.ShirtSize,
        DrinkTickets = x.DrinkTickets,
        TivoliSheets = x.TivoliSheets,
        IsComplete = x.FullName != "" && x.Address != "" && x.Phone != "" && x.ShirtSize != "" &&
            groupMembers.Any(m => m.UserId == x.UserId) &&
            !groupMembers.Any(m => m.UserId == x.UserId && m.ChildName == ""),
        EmailNotifications = x.EmailNotifications,
        UpdatedAt = x.UpdatedAt
    };

    public static Profile ToEntity(this SaveProfileDto dto, Guid userId)
    {
        var entity = new Profile { UserId = userId };
        dto.ApplyTo(entity);
        return entity;
    }

    public static void ApplyTo(this SaveProfileDto dto, Profile entity)
    {
        entity.FullName = dto.FullName.Trim();
        entity.Address = dto.Address.Trim();
        entity.Phone = dto.Phone.Trim();
        entity.ShirtSize = dto.ShirtSize.Trim();
        entity.DrinkTickets = dto.DrinkTickets;
        entity.TivoliSheets = dto.TivoliSheets;
    }
}
