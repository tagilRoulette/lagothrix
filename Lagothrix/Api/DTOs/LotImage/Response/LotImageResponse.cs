using Dal.Entities.LotImage;

namespace Api.DTOs.LotImage.Response;

public record LotImageResponse(Guid Id, int SortOrder)
{
    public static LotImageResponse FromEntity(LotImageEntity entity)
    {
        return new(
            entity.Id,
            entity.SortOrder
            );
    }
}
