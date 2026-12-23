namespace Api.DTOs.LotImage.Response;

public record LotImagesListResponse(IReadOnlyCollection<LotImageResponse> images);
