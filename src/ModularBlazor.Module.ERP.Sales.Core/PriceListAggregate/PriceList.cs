namespace ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;

/// <summary>A price typed on a price list.</summary>
/// <param name="MinQuantity">The smallest quantity the price applies to: a price for 100 or more is a quantity break.</param>
public sealed record PriceLineInput(string? Item, decimal Price, decimal MinQuantity, DateOnly? ValidFrom, DateOnly? ValidTo);

public sealed class PriceLine
{
    private PriceLine() { } // EF Core

    internal PriceLine(string item, decimal price, decimal minQuantity, DateOnly? validFrom, DateOnly? validTo) =>
        (ItemCode, Price, MinQuantity, ValidFrom, ValidTo) = (item, price, minQuantity, validFrom, validTo);

    public int Id { get; private set; }
    public string ItemCode { get; private set; } = "";
    public decimal Price { get; private set; }
    public decimal MinQuantity { get; private set; }
    public DateOnly? ValidFrom { get; private set; }
    public DateOnly? ValidTo { get; private set; }

    internal bool Applies(decimal quantity, DateOnly date) =>
        quantity >= MinQuantity && (ValidFrom is null || ValidFrom <= date) && (ValidTo is null || date <= ValidTo);
}

/// <summary>
/// Prices of items in the company's currency. A line holds a price for an item from a quantity, between two optional dates;
/// the price for a sale is the one with the highest minimum quantity that applies (then the latest start).
/// </summary>
public sealed class PriceList : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 2000;

    private readonly List<PriceLine> _lines = [];

    private PriceList() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string Currency { get; private set; } = "";
    public bool IsActive { get; private set; }

    /// <summary>The list used for a customer that has none of its own. One per company.</summary>
    public bool IsDefault { get; private set; }

    public int Version { get; private set; }
    public IReadOnlyList<PriceLine> Lines => _lines;

    public static PriceList Create(string companyCode, string code, string? nameEn, string? nameAr, string currency, bool isDefault, IReadOnlyList<PriceLineInput> lines)
    {
        var list = new PriceList { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Code = Rules.Code(code), Currency = currency, IsActive = true };
        list.Set(nameEn, nameAr, true, isDefault, lines);
        return list;
    }

    public void Update(string? nameEn, string? nameAr, bool isActive, bool isDefault, IReadOnlyList<PriceLineInput> lines)
    {
        Set(nameEn, nameAr, isActive, isDefault, lines);
        Version++;
    }

    /// <summary>The price of an item for a quantity on a date; null when no line applies.</summary>
    public decimal? PriceFor(string item, decimal quantity, DateOnly date) =>
        _lines.Where(l => l.ItemCode == item && l.Applies(quantity, date))
            .OrderByDescending(l => l.MinQuantity).ThenByDescending(l => l.ValidFrom ?? DateOnly.MinValue).FirstOrDefault()?.Price;

    private void Set(string? nameEn, string? nameAr, bool isActive, bool isDefault, IReadOnlyList<PriceLineInput> inputs)
    {
        if (isDefault && !isActive) throw new DomainException("The default price list is active.");
        if (inputs.Count > MaxLines) throw new DomainException($"A price list has at most {MaxLines} lines.");
        var lines = new List<PriceLine>();
        foreach (var input in inputs)
        {
            var item = Rules.Code(input.Item, 30);
            if (input.Price < 0 || input.Price > Rules.MaxAmount || decimal.Round(input.Price, 6) != input.Price)
                throw new DomainException($"{item}: the price is not negative, with at most 6 decimals.");
            if (input.MinQuantity < 0 || input.MinQuantity > Rules.MaxAmount || decimal.Round(input.MinQuantity, 4) != input.MinQuantity)
                throw new DomainException($"{item}: the minimum quantity is not negative, with at most 4 decimals.");
            if (input.ValidFrom is not null && input.ValidTo is not null && input.ValidTo < input.ValidFrom)
                throw new DomainException($"{item}: the price ends before it starts.");
            if (lines.Any(l => l.ItemCode == item && l.MinQuantity == input.MinQuantity && l.ValidFrom == input.ValidFrom))
                throw new DomainException($"{item} has two prices from the same quantity and date.");
            lines.Add(new PriceLine(item, Rules.Cost(input.Price), input.MinQuantity, input.ValidFrom, input.ValidTo));
        }
        (NameEn, NameAr) = Rules.Names(nameEn, nameAr);
        (IsActive, IsDefault) = (isActive, isDefault);
        _lines.Clear();
        _lines.AddRange(lines);
    }
}

/// <summary>Which price list a customer buys by.</summary>
public sealed class CustomerPriceList : AggregateRoot<int>, ITenantOwned
{
    private CustomerPriceList() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string CustomerCode { get; private set; } = "";
    public string PriceListCode { get; private set; } = "";
    public int Version { get; private set; }

    public static CustomerPriceList Create(string companyCode, string customerCode, string priceListCode) =>
        new() { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), CustomerCode = Rules.Code(customerCode, 30), PriceListCode = Rules.Code(priceListCode) };

    public void Change(string priceListCode)
    {
        PriceListCode = Rules.Code(priceListCode);
        Version++;
    }
}

public sealed class PriceListByCodeSpec : SingleResultSpecification<PriceList>
{
    public PriceListByCodeSpec(string companyCode, string code) => Query.Where(p => p.CompanyCode == companyCode && p.Code == code);
}

public sealed class DefaultPriceListSpec : SingleResultSpecification<PriceList>
{
    public DefaultPriceListSpec(string companyCode) => Query.Where(p => p.CompanyCode == companyCode && p.IsDefault);
}

public sealed class PriceListsSpec : Specification<PriceList>
{
    public PriceListsSpec(string companyCode) => Query.Where(p => p.CompanyCode == companyCode).OrderBy(p => p.Code).AsNoTracking();
}

public sealed class CustomerPriceListSpec : SingleResultSpecification<CustomerPriceList>
{
    public CustomerPriceListSpec(string companyCode, string customerCode) => Query.Where(c => c.CompanyCode == companyCode && c.CustomerCode == customerCode);
}

public sealed class CustomerPriceListsSpec : Specification<CustomerPriceList>
{
    public CustomerPriceListsSpec(string companyCode) => Query.Where(c => c.CompanyCode == companyCode).OrderBy(c => c.CustomerCode).AsNoTracking();
}
