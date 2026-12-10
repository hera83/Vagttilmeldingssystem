using web.Data.Models;
using web.Repositories.Groups.Dtos;

namespace web.Repositories.Groups.Mappers;

public static class GroupMapper
{
    public static Group ToEntity(this CreateGroupDto dto) => new()
    {
        Name = dto.Name.Trim()
    };
}
