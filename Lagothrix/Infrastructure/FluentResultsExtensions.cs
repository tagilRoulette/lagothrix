using FluentResults;

namespace Infrastructure;

public static class FluentResultsExtensions
{
    public static Result<TOut> Bind<TIn, TOut>(
        this Result<TIn> input,
        Func<TIn, TOut> action
        )
    {
        return input.Bind(inp => Result.Try(() => action(inp)));
    }
}
