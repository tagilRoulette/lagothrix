using Dal.Entities;

namespace Api.DTOs.User.Response;

public record UserResponse(
    Guid Id,
    string Name,
    string Email,
    DateTime RegistrationDateTime)
{ 
    public static UserResponse FromEntity(UserEntity entity)
    {
        return new(entity.Id, entity.UserName!, entity.Email!, entity.CreatedAt);
    }
}