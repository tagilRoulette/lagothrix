namespace Api.DTOs.AiEstimation;

public record AiEstimationResponse(decimal Value, Guid Id, DateTime EstimatedAt);

    //[HttpGet]
    //public async Task<IActionResult> GetLastAiEstimatedValueAsync()
    //{

    //}
