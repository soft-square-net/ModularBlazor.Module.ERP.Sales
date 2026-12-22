using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Pricing;

/// <summary>
/// What the writer types for a line: <paramref name="UnitPrice"/> left out takes the price list's price; another price
/// needs an <paramref name="OverrideReason"/>.
/// </summary>
/// <param name="LineNumber">The line of the document it changes; left out, a new line.</param>
public sealed record SalesLineInput(int? LineNumber, string? Item, string? Description, decimal Quantity, decimal? UnitPrice = null, string? OverrideReason = null);

/// <summary>Which price list a sale uses, and the prices it gives.</summary>
public sealed class PriceBook(IReadRepository<PriceList> lists, IReadRepository<CustomerPriceList> assigned)
{
    /// <summary>
    /// The list named, else the customer's own, else the company's default; null when there is none. A list in another
    /// currency than the document's is refused: prices are not converted.
    /// </summary>
    public async Task<Result<PriceList?>> ListForAsync(string company, string customer, string? code, string currency, CancellationToken ct)
    {
        PriceList? list;
        if (!string.IsNullOrWhiteSpace(code))
        {
            list = await lists.FirstOrDefaultAsync(new PriceListByCodeSpec(company, code.Trim().ToUpperInvariant()), ct);
            if (list is null) return Result<PriceList?>.Invalid(new ValidationError("priceList", $"There is no price list {code.Trim().ToUpperInvariant()}."));
        }
        else if (await assigned.FirstOrDefaultAsync(new CustomerPriceListSpec(company, customer.Trim().ToUpperInvariant()), ct) is { } own)
            list = await lists.FirstOrDefaultAsync(new PriceListByCodeSpec(company, own.PriceListCode), ct);
        else
            list = await lists.FirstOrDefaultAsync(new DefaultPriceListSpec(company), ct);

        if (list is null) return Result<PriceList?>.Success(null);
        if (!list.IsActive) return Result<PriceList?>.Invalid(new ValidationError("priceList", $"The price list {list.Code} is not active."));
        if (list.Currency != currency)
            return Result<PriceList?>.Invalid(new ValidationError("priceList", $"The price list {list.Code} is in {list.Currency}, the document is in {currency}."));
        return Result<PriceList?>.Success(list);
    }

    /// <summary>The lines with their prices settled on <paramref name="date"/>.</summary>
    public static Result<IReadOnlyList<PricedLine>> Price(IReadOnlyList<SalesLineInput> inputs, PriceList? list, DateOnly date)
    {
        var priced = new List<PricedLine>();
        foreach (var input in inputs)
        {
            var item = (input.Item ?? "").Trim().ToUpperInvariant();
            var listed = list is null || item.Length == 0 ? null : list.PriceFor(item, input.Quantity, date);
            var price = input.UnitPrice ?? listed;
            if (price is null)
                return Result<IReadOnlyList<PricedLine>>.Invalid(new ValidationError("price", $"{item}: there is no price on the price list for this quantity; type a price."));
            priced.Add(new PricedLine(input.LineNumber, input.Item, input.Description, input.Quantity, price.Value, listed, input.OverrideReason));
        }
        return Result<IReadOnlyList<PricedLine>>.Success(priced);
    }
}
