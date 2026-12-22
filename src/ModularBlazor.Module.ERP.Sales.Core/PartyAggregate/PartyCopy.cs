namespace ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;

/// <summary>
/// What Sales keeps of a MasterData party (customers and customers belong to the tenant). MasterData owns it; this
/// copy follows its events. Only customers can be ordered from.
/// </summary>
public sealed class PartyCopy : AggregateRoot<int>, ITenantOwned
{
    public const int CodeMaxLength = 30;

    private PartyCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public bool IsCustomer { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>What the customer may owe at most (MasterData's); null: no limit. Checked when an order is approved.</summary>
    public decimal? CreditLimit { get; private set; }

    public int SourceVersion { get; private set; }

    public static PartyCopy Create(string code, string nameEn, string nameAr, bool isCustomer, bool isActive, int version, decimal? creditLimit = null) =>
        new() { Code = code, NameEn = nameEn, NameAr = nameAr, IsCustomer = isCustomer, IsActive = isActive, SourceVersion = version, CreditLimit = creditLimit };

    /// <summary>Events can arrive out of order: an older version changes nothing.</summary>
    public void Apply(string nameEn, string nameAr, bool isCustomer, bool isActive, int version, decimal? creditLimit = null)
    {
        if (version <= SourceVersion) return;
        (NameEn, NameAr, IsCustomer, IsActive, SourceVersion, CreditLimit) = (nameEn, nameAr, isCustomer, isActive, version, creditLimit);
    }
}

public sealed class PartyCopyByCodeSpec : SingleResultSpecification<PartyCopy>
{
    public PartyCopyByCodeSpec(string code) => Query.Where(p => p.Code == code);
}

/// <summary>A page of customers by code, untracked. <c>search</c> looks in codes and names.</summary>
public sealed class CustomersPageSpec : Specification<PartyCopy>
{
    public CustomersPageSpec(string? search, int page, int pageSize)
    {
        Query.Where(p => p.IsCustomer);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(p => p.Code.ToLower().Contains(text) || p.NameEn.ToLower().Contains(text) || p.NameAr.ToLower().Contains(text));
        }
        Query.OrderBy(p => p.Code).Skip((page - 1) * pageSize).Take(pageSize).AsNoTracking();
    }
}
