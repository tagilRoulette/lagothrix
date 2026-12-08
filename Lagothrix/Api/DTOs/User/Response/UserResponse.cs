namespace Api.DTOs.User.Response;

public record UserResponse(
    Guid Id,
    string Name,
    string Email,
    DateTime RegistrationDateTime);