using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Companies;
using ModularBlazor.Module.ERP.Sales.UseCases.Parties;

namespace ModularBlazor.Module.ERP.Sales.UseCases.PriceLists;

public sealed record PriceLineDto(string ItemCode, decimal Price, decimal MinQuantity, DateOnly? ValidFrom, DateOnly? ValidTo)
{
    public static PriceLineDto From(PriceLine l) => new(l.ItemCode, l.Price, l.MinQuantity, l.ValidFrom, l.ValidTo);
}

public sealed record PriceListSummaryDto(string Code, string NameEn, string NameAr, string Currency, bool IsActive, bool IsDefault, int LineCount, int Version)
{
    public static PriceListSummaryDto From(PriceList p) => new(p.Code, p.NameEn, p.NameAr, p.Currency, p.IsActive, p.IsDefault, p.Lines.Count, p.Version);
}

public sealed record PriceListDto(
    string CompanyCode, string Code, string NameEn, string NameAr, string Currency, bool IsActive, bool IsDefault, int Version, IReadOnlyList<PriceLineDto> Lines)
{
    public static PriceListDto From(PriceList p) => new(p.CompanyCode, p.Code, p.NameEn, p.NameAr, p.Currency, p.IsActive, p.IsDefault, p.Version,
        [.. p.Lines.OrderBy(l => l.ItemCode).ThenBy(l => l.MinQuantity).ThenBy(l => l.ValidFrom).Select(PriceLineDto.From)]);
}

public sealed record ListPriceListsQuery(string Company) : IQuery<Result<IReadOnlyList<PriceListSummaryDto>>>;

public sealed class ListPriceListsHandler(IReadRepository<PriceList> lists) : IQueryHandler<ListPriceListsQuery, Result<IReadOnlyList<PriceListSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<PriceListSummaryDto>>> Handle(ListPriceListsQuery query, CancellationToken ct) =>
        Result<IReadOnlyList<PriceListSummaryDto>>.Success([.. (await lists.ListAsync(new PriceListsSpec(query.Company.Trim().ToUpperInvariant()), ct)).Select(PriceListSummaryDto.From)]);
}

public sealed record GetPriceListQuery(string Company, string Code) : IQuery<Result<PriceListDto>>;

public sealed class GetPriceListHandler(IReadRepository<PriceList> lists) : IQueryHandler<GetPriceListQuery, Result<PriceListDto>>
{
    public async ValueTask<Result<PriceListDto>> Handle(GetPriceListQuery query, CancellationToken ct) =>
        await lists.FirstOrDefaultAsync(new PriceListByCodeSpec(query.Company.Trim().ToUpperInvariant(), query.Code.Trim().ToUpperInvariant()), ct) is { } list
            ? PriceListDto.From(list)
            : Result<PriceListDto>.NotFound("There is no such price list.");
}

public sealed record PriceListBody(string? NameEn, string? NameAr, bool IsActive, bool IsDefault, IReadOnlyList<PriceLineInput> Lines);

/// <summary>Makes a price list in the company's currency.</summary>
public sealed record CreatePriceListCommand(string Company, string Code, PriceListBody Body) : ICommand<Result<PriceListDto>>;

public sealed class CreatePriceListHandler(IRepository<PriceList> lists, CompanyDirectory companies) : ICommandHandler<CreatePriceListCommand, Result<PriceListDto>>
{
    public async ValueTask<Result<PriceListDto>> Handle(CreatePriceListCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PriceListDto>();
        var code = command.Code.Trim().ToUpperInvariant();
        if (await lists.AnyAsync(new PriceListByCodeSpec(company.Value.Code, code), ct)) return Result<PriceListDto>.Conflict($"There is a price list {code} already.");

        var b = command.Body;
        var list = PriceList.Create(company.Value.Code, code, b.NameEn, b.NameAr, company.Value.BaseCurrency, b.IsDefault, b.Lines);
        if (b.IsDefault) await DefaultOf.ClearAsync(lists, company.Value.Code, code, ct);
        await lists.AddAsync(list, ct);
        return PriceListDto.From(list);
    }
}

public sealed record UpdatePriceListCommand(string Company, string Code, int Version, PriceListBody Body) : ICommand<Result<PriceListDto>>;

public sealed class UpdatePriceListHandler(IRepository<PriceList> lists) : ICommandHandler<UpdatePriceListCommand, Result<PriceListDto>>
{
    public async ValueTask<Result<PriceListDto>> Handle(UpdatePriceListCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var code = command.Code.Trim().ToUpperInvariant();
        if (await lists.FirstOrDefaultAsync(new PriceListByCodeSpec(company, code), ct) is not { } list) return Result<PriceListDto>.NotFound("There is no such price list.");
        if (list.Version != command.Version) return Result<PriceListDto>.Conflict(Stale.Message("The price list"));

        var b = command.Body;
        list.Update(b.NameEn, b.NameAr, b.IsActive, b.IsDefault, b.Lines);
        if (b.IsDefault) await DefaultOf.ClearAsync(lists, company, code, ct);
        await lists.UpdateAsync(list, ct);
        return PriceListDto.From(list);
    }
}

/// <summary>One default per company: making a list the default takes the mark off the other.</summary>
internal static class DefaultOf
{
    public static async Task ClearAsync(IRepository<PriceList> lists, string company, string keep, CancellationToken ct)
    {
        if (await lists.FirstOrDefaultAsync(new DefaultPriceListSpec(company), ct) is { } other && other.Code != keep)
        {
            other.Update(other.NameEn, other.NameAr, other.IsActive, false, [.. other.Lines.Select(l => new PriceLineInput(l.ItemCode, l.Price, l.MinQuantity, l.ValidFrom, l.ValidTo))]);
            await lists.UpdateAsync(other, ct);
        }
    }
}

public sealed record CustomerPriceListDto(string CustomerCode, string PriceListCode, int Version)
{
    public static CustomerPriceListDto From(CustomerPriceList c) => new(c.CustomerCode, c.PriceListCode, c.Version);
}

public sealed record ListCustomerPriceListsQuery(string Company) : IQuery<Result<IReadOnlyList<CustomerPriceListDto>>>;

public sealed class ListCustomerPriceListsHandler(IReadRepository<CustomerPriceList> rows) : IQueryHandler<ListCustomerPriceListsQuery, Result<IReadOnlyList<CustomerPriceListDto>>>
{
    public async ValueTask<Result<IReadOnlyList<CustomerPriceListDto>>> Handle(ListCustomerPriceListsQuery query, CancellationToken ct) =>
        Result<IReadOnlyList<CustomerPriceListDto>>.Success([.. (await rows.ListAsync(new CustomerPriceListsSpec(query.Company.Trim().ToUpperInvariant()), ct)).Select(CustomerPriceListDto.From)]);
}

/// <summary>Sets the price list a customer buys by. Version 0 adds the customer's row.</summary>
public sealed record SetCustomerPriceListCommand(string Company, string Customer, string PriceList, int Version) : ICommand<Result<CustomerPriceListDto>>;

public sealed class SetCustomerPriceListHandler(IRepository<CustomerPriceList> rows, IReadRepository<PriceList> lists, CompanyDirectory companies, CustomerDirectory customers)
    : ICommandHandler<SetCustomerPriceListCommand, Result<CustomerPriceListDto>>
{
    public async ValueTask<Result<CustomerPriceListDto>> Handle(SetCustomerPriceListCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, CustomerPriceListDto>();
        var customer = await customers.FindAsync(command.Customer, ct);
        if (!customer.IsSuccess) return customer.As<PartyCopy, CustomerPriceListDto>();
        if (!customer.Value.IsCustomer) return Result<CustomerPriceListDto>.Invalid(new ValidationError("customer", $"{customer.Value.Code} is not a customer."));
        var code = command.PriceList.Trim().ToUpperInvariant();
        if (!await lists.AnyAsync(new PriceListByCodeSpec(company.Value.Code, code), ct)) return Result<CustomerPriceListDto>.Invalid(new ValidationError("priceList", $"There is no price list {code}."));

        var saved = await rows.FirstOrDefaultAsync(new CustomerPriceListSpec(company.Value.Code, customer.Value.Code), ct);
        if (saved is null)
        {
            if (command.Version != 0) return Result<CustomerPriceListDto>.Conflict(Stale.Message("The customer's price list"));
            saved = CustomerPriceList.Create(company.Value.Code, customer.Value.Code, code);
            await rows.AddAsync(saved, ct);
        }
        else
        {
            if (saved.Version != command.Version) return Result<CustomerPriceListDto>.Conflict(Stale.Message("The customer's price list"));
            saved.Change(code);
            await rows.UpdateAsync(saved, ct);
        }
        return CustomerPriceListDto.From(saved);
    }
}

public sealed record RemoveCustomerPriceListCommand(string Company, string Customer, int Version) : ICommand<Result>;

public sealed class RemoveCustomerPriceListHandler(IRepository<CustomerPriceList> rows) : ICommandHandler<RemoveCustomerPriceListCommand, Result>
{
    public async ValueTask<Result> Handle(RemoveCustomerPriceListCommand command, CancellationToken ct)
    {
        if (await rows.FirstOrDefaultAsync(new CustomerPriceListSpec(command.Company.Trim().ToUpperInvariant(), command.Customer.Trim().ToUpperInvariant()), ct) is not { } saved)
            return Result.NotFound("That customer has no price list of its own.");
        if (saved.Version != command.Version) return Result.Conflict(Stale.Message("The customer's price list"));
        await rows.DeleteAsync(saved, ct);
        return Result.Success();
    }
}
