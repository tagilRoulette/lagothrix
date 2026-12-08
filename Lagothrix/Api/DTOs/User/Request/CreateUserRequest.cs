namespace Api.DTOs.User.Request;

public record CreateUserRequest(string UserName, string Email, string Password);