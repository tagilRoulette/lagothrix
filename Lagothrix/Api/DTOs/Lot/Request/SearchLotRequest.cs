using Dal.Entities.Lot;
using Logic;

namespace Api.DTOs.Lot.Request;

public record SearchLotRequest(string? SearchText,
    Guid? CategoryId,
    LotType? LotType,
    PriceFork? PriceFork,
    string? DesiredExchange)
{
    public bool IsLotMatch(LotEntity lot)
    {
        bool containsSearchText = SearchText == null
            || lot.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || (lot.Description != null && lot.Description.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        bool isInPriceFork = !PriceFork.HasValue
            || (lot.EstimatedValue >= PriceFork.Value.LowerLimit && lot.EstimatedValue <= PriceFork.Value.UpperLimit);
        bool containsDesiredExchange = DesiredExchange == null
            || (lot.DesiredExchange != null && lot.DesiredExchange.Contains(DesiredExchange, StringComparison.OrdinalIgnoreCase));

        return containsSearchText
            && (!CategoryId.HasValue || CategoryId == lot.CategoryId)
            && (!LotType.HasValue || LotType == lot.Type)
            && isInPriceFork
            && containsDesiredExchange;
    }
}
