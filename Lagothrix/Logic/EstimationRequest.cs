using Dal.Entities.Lot;

namespace Logic;

public record EstimationRequest(
    string Title,
    string? Description,
    string LotType,
    string Category)
{
    public static EstimationRequest FromLotEntity(LotEntity lot, string categoryName)
    {
        return new(
            lot.Title,
            lot.Description,
            lot.Type.ToString(format: null),
            categoryName
            );
    }
}
