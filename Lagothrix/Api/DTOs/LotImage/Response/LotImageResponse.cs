using System.Security.Cryptography.Xml;
using Dal.Entities.LotImage;

namespace Api.DTOs.LotImage.Response;

public record LotImageResponse(Guid Id, int SortOrder, string FileName)
{
    public static LotImageResponse FromEntity(LotImageEntity entity)
    {
        string fileName = Path.GetFileName(entity.Url);
        return new(
            entity.Id,
            entity.SortOrder,
            fileName);
    }
}
