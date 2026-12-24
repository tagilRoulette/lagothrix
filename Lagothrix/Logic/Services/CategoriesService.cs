using Dal.Repositories.Interfaces;
using Logic.Models;
using Logic.Services.Interfaces;

namespace Logic.Services;
public class CategoriesService : ICategoriesService
{
    private readonly ICategoriesRepository _categoriesRepository;
    private readonly IAiAssistantService _pricePredictorService;

    public CategoriesService(
        ICategoriesRepository categoriesRepository,
        IAiAssistantService pricePredictorService)
    {
        _categoriesRepository = categoriesRepository;
        _pricePredictorService = pricePredictorService;
    }

    public async Task<ICollection<CategoryModel>> GetAllAsync(CancellationToken cancellationToken)
    {
        var categoryEntities = await _categoriesRepository.GetAllAsync(cancellationToken);
        return [.. categoryEntities.Select(c => new CategoryModel(c.Id, c.Name))];
    }

    public async Task<ICollection<LotModel>> GetLotsByCategoryIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var lotEntities = await _categoriesRepository.GetLotsByCategoryIdAsync(id, cancellationToken);
        var lotModelsTask = lotEntities
            .Where(lot => lot.CategoryId == id)
            .Select(lot => (lot, estimationRequest: new EstimationRequest(lot.Title, lot.Description, lot.Type.ToString(), lot.Category.Name)))
            .Select(async modelInfo =>
            {
                var estimatedValue = await _pricePredictorService.GetPriceRecommendationAsync(modelInfo.estimationRequest, cancellationToken);
                return (modelInfo.lot, estimatedValue);
            })
            .Select(async modelInfo =>
            {
                (var lot, var estimatedValue) = await modelInfo;
                return LotModel.FromEntity(lot, estimatedValue);
            });

        List<LotModel> result = new();
        foreach (var task in lotModelsTask)
        {
            result.Add(await task);
        }
        return result;
    }
}
