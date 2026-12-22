namespace ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;

/// <summary>
/// A company's sales settings. Nothing is stored until one is changed: a company without a row has no approval limit.
/// </summary>
public sealed class SalesSettings : AggregateRoot<int>, ITenantOwned
{
    private SalesSettings() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";

    /// <summary>The largest order (in the company's currency) an approver without a limit of their own may approve; null: any.</summary>
    public decimal? DefaultApprovalLimit { get; private set; }

    public int Version { get; private set; }

    public static SalesSettings Create(string companyCode, decimal? defaultApprovalLimit)
    {
        var settings = new SalesSettings { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength) };
        settings.Set(defaultApprovalLimit);
        return settings;
    }

    public void Update(decimal? defaultApprovalLimit)
    {
        Set(defaultApprovalLimit);
        Version++;
    }

    private void Set(decimal? defaultApprovalLimit)
    {
        if (defaultApprovalLimit is < 0 or > Rules.MaxAmount)
            throw new DomainException("An approval limit is not negative.");
        DefaultApprovalLimit = defaultApprovalLimit is null ? null : Rules.Money(defaultApprovalLimit.Value);
    }
}

public sealed class SalesSettingsSpec : SingleResultSpecification<SalesSettings>
{
    public SalesSettingsSpec(string companyCode) => Query.Where(s => s.CompanyCode == companyCode);
}

/// <summary>What one user may approve in a company: orders up to the limit; null: any. Overrides the company's default.</summary>
public sealed class ApprovalLimit : AggregateRoot<int>, ITenantOwned
{
    public const int UserMaxLength = 100;

    private ApprovalLimit() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string UserId { get; private set; } = "";
    public decimal? Limit { get; private set; }
    public int Version { get; private set; }

    public static ApprovalLimit Create(string companyCode, string userId, decimal? limit)
    {
        var user = userId?.Trim() ?? "";
        if (user.Length is 0 or > UserMaxLength) throw new DomainException($"A user is 1 to {UserMaxLength} characters.");
        var row = new ApprovalLimit { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), UserId = user };
        row.Set(limit);
        return row;
    }

    public void Update(decimal? limit)
    {
        Set(limit);
        Version++;
    }

    private void Set(decimal? limit)
    {
        if (limit is < 0 or > Rules.MaxAmount) throw new DomainException("An approval limit is not negative.");
        Limit = limit is null ? null : Rules.Money(limit.Value);
    }
}

public sealed class ApprovalLimitsSpec : Specification<ApprovalLimit>
{
    public ApprovalLimitsSpec(string companyCode) => Query.Where(l => l.CompanyCode == companyCode).OrderBy(l => l.UserId).AsNoTracking();
}

public sealed class ApprovalLimitOfUserSpec : SingleResultSpecification<ApprovalLimit>
{
    public ApprovalLimitOfUserSpec(string companyCode, string userId) => Query.Where(l => l.CompanyCode == companyCode && l.UserId == userId);
}
