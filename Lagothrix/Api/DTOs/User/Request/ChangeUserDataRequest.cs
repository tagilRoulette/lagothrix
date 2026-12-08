namespace Api.DTOs.User.Request;

public record ChangeUserDataRequest(
    string? Username,
    string? Email,
    string? Password);
