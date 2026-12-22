using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Parties;

public sealed record CustomerDto(string Code, string NameEn, string NameAr, bool IsActive)
{
    public static CustomerDto From(PartyCopy p) => new(p.Code, p.NameEn, p.NameAr, p.IsActive);
}

public sealed record CustomerPage(IReadOnlyList<CustomerDto> Items, int Page, int PageSize, int Total);

public sealed record ListCustomersQuery(string? Search, int Page = 1, int PageSize = 20) : IQuery<Result<CustomerPage>>;

public sealed class ListCustomersHandler(IReadRepository<PartyCopy> parties, IOptions<SalesOptions> options)
    : IQueryHandler<ListCustomersQuery, Result<CustomerPage>>
{
    public async ValueTask<Result<CustomerPage>> Handle(ListCustomersQuery query, CancellationToken ct)
    {
        if (query.Page is < 1 or > 1_000_000 || query.PageSize < 1 || query.PageSize > options.Value.MaxPageSize)
            return Result<CustomerPage>.Invalid(new ValidationError("page", $"The page starts at 1 and holds 1 to {options.Value.MaxPageSize} customers."));
        var spec = new CustomersPageSpec(query.Search, query.Page, query.PageSize);
        return new CustomerPage([.. (await parties.ListAsync(spec, ct)).Select(CustomerDto.From)], query.Page, query.PageSize, await parties.CountAsync(spec, ct));
    }
}

/// <summary>
/// A customer, from this module's copy. One it has not heard of (made before Sales was installed) is asked of
/// MasterData once, as the caller, and kept.
/// </summary>
public sealed class CustomerDirectory(IRepository<PartyCopy> copies, IPartyLookup masterData)
{
    public async Task<Result<PartyCopy>> FindAsync(string code, CancellationToken ct)
    {
        code = code.Trim().ToUpperInvariant();
        if (await copies.FirstOrDefaultAsync(new PartyCopyByCodeSpec(code), ct) is { } copy) return copy;
        try
        {
            if (await masterData.FindAsync(code, ct) is not { } party)
                return Result<PartyCopy>.NotFound($"There is no customer {code}.");
            return await copies.AddAsync(PartyCopy.Create(party.Code, party.NameEn, party.NameAr, party.IsCustomer, party.IsActive, party.Version, party.CreditLimit), ct);
        }
        catch (MasterDataUnavailableException)
        {
            return Result<PartyCopy>.Unavailable("MasterData cannot be reached, so the customer cannot be checked. Try again later.");
        }
    }
}

/// <summary>This module's copy of what it reads from <c>erp-masterdata.party-changed.v1</c>.</summary>
public sealed record PartyChanged(
    string Code, string NameEn, string NameAr, bool IsCustomer, bool IsSupplier, string? TaxRegistrationNumber, string Country,
    string? PaymentTermCode, bool IsActive, int Version, decimal? CreditLimit = null);

/// <summary>Keeps a party, new or changed. The platform saves with the inbox row, so it never saves.</summary>
public sealed class PartyChangedHandler(IRepository<PartyCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var party = envelope.DataAs<PartyChanged>();
        if (await copies.FirstOrDefaultAsync(new PartyCopyByCodeSpec(party.Code), ct) is { } copy)
            copy.Apply(party.NameEn, party.NameAr, party.IsCustomer, party.IsActive, party.Version, party.CreditLimit);
        else
            await copies.AddAsync(PartyCopy.Create(party.Code, party.NameEn, party.NameAr, party.IsCustomer, party.IsActive, party.Version, party.CreditLimit), ct);
    }
}
