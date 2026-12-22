using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Companies;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Parties;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Quotations;

public sealed record QuotationLineDto(int LineNumber, string ItemCode, string? Description, decimal Quantity, decimal UnitPrice, decimal? ListPrice, string? OverrideReason, decimal Total)
{
    public static QuotationLineDto From(QuotationLine l) => new(l.LineNumber, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, l.ListPrice, l.OverrideReason, l.Total);
}

/// <param name="IsExpired">Sent and past its date.</param>
public sealed record QuotationSummaryDto(
    int Id, string? Number, QuotationStatus Status, string CustomerCode, DateOnly QuotationDate, DateOnly ValidUntil, decimal Total, string Currency, bool IsExpired)
{
    public static QuotationSummaryDto From(Quotation q, DateOnly today) =>
        new(q.Id, q.Number, q.Status, q.CustomerCode, q.QuotationDate, q.ValidUntil, q.Total, q.Currency, q.IsExpired(today));
}

public sealed record QuotationDto(
    int Id, string CompanyCode, string? Number, QuotationStatus Status, string CustomerCode, string Currency, string? PriceListCode, DateOnly QuotationDate,
    DateOnly ValidUntil, string? Reference, string? Notes, int? OrderId, string CreatedBy, decimal Total, bool IsExpired, int Version, IReadOnlyList<QuotationLineDto> Lines)
{
    public static QuotationDto From(Quotation q, DateOnly today) => new(
        q.Id, q.CompanyCode, q.Number, q.Status, q.CustomerCode, q.Currency, q.PriceListCode, q.QuotationDate, q.ValidUntil, q.Reference, q.Notes, q.OrderId, q.CreatedBy,
        q.Total, q.IsExpired(today), q.Version, [.. q.Lines.OrderBy(l => l.LineNumber).Select(QuotationLineDto.From)]);
}

public sealed record QuotationPageDto(IReadOnlyList<QuotationSummaryDto> Items, int Total);

internal static class Today
{
    public static DateOnly Of(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}

public sealed record ListQuotationsQuery(string Company, QuotationStatus? Status, string? Customer, int Skip, int Take) : IQuery<Result<QuotationPageDto>>;

public sealed class ListQuotationsHandler(IReadRepository<Quotation> quotations, TimeProvider clock) : IQueryHandler<ListQuotationsQuery, Result<QuotationPageDto>>
{
    public const int MaxTake = 100;

    public async ValueTask<Result<QuotationPageDto>> Handle(ListQuotationsQuery query, CancellationToken ct)
    {
        var company = query.Company.Trim().ToUpperInvariant();
        var customer = string.IsNullOrWhiteSpace(query.Customer) ? null : query.Customer.Trim().ToUpperInvariant();
        var today = Today.Of(clock);
        var page = await quotations.ListAsync(new QuotationPageSpec(company, query.Status, customer, Math.Max(query.Skip, 0), Math.Clamp(query.Take, 1, MaxTake)), ct);
        return new QuotationPageDto([.. page.Select(q => QuotationSummaryDto.From(q, today))], await quotations.CountAsync(new QuotationCountSpec(company, query.Status, customer), ct));
    }
}

public sealed record GetQuotationQuery(string Company, int Id) : IQuery<Result<QuotationDto>>;

public sealed class GetQuotationHandler(IReadRepository<Quotation> quotations, TimeProvider clock) : IQueryHandler<GetQuotationQuery, Result<QuotationDto>>
{
    public async ValueTask<Result<QuotationDto>> Handle(GetQuotationQuery query, CancellationToken ct) =>
        await quotations.FirstOrDefaultAsync(new QuotationSpec(query.Company.Trim().ToUpperInvariant(), query.Id), ct) is { } q
            ? QuotationDto.From(q, Today.Of(clock))
            : Result<QuotationDto>.NotFound("There is no such quotation.");
}

public sealed record QuotationBody(string Customer, string? PriceList, DateOnly QuotationDate, DateOnly ValidUntil, string? Reference, string? Notes, IReadOnlyList<SalesLineInput> Lines);

public sealed record CreateQuotationCommand(string Company, QuotationBody Body) : ICommand<Result<QuotationDto>>;

public sealed class CreateQuotationHandler(
    IRepository<Quotation> quotations, CompanyDirectory companies, CustomerDirectory customers, IReadRepository<ItemCopy> items, PriceBook prices, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateQuotationCommand, Result<QuotationDto>>
{
    public async ValueTask<Result<QuotationDto>> Handle(CreateQuotationCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, QuotationDto>();
        if (!company.Value.IsActive) return Result<QuotationDto>.Invalid(new ValidationError("company", $"The company {company.Value.Code} is not active."));

        var b = command.Body;
        if (await SalesChecks.CheckAsync<QuotationDto>(customers, items, b.Customer, b.Lines.Select(l => l.Item ?? ""), ct) is { } refusal) return refusal;
        var list = await prices.ListForAsync(company.Value.Code, b.Customer, b.PriceList, company.Value.BaseCurrency, ct);
        if (!list.IsSuccess) return list.As<PriceList, QuotationDto>();
        var priced = PriceBook.Price(b.Lines, list.Value, b.QuotationDate);
        if (!priced.IsSuccess) return priced.As<IReadOnlyList<PricedLine>, QuotationDto>();

        var quotation = Quotation.Create(company.Value.Code, b.Customer, company.Value.BaseCurrency, list.Value?.Code, b.QuotationDate, b.ValidUntil, b.Reference, b.Notes,
            priced.Value, access.UserId ?? "", clock.GetUtcNow());
        await quotations.AddAsync(quotation, ct);
        return QuotationDto.From(quotation, Today.Of(clock));
    }
}

public sealed record UpdateQuotationCommand(string Company, int Id, int Version, QuotationBody Body) : ICommand<Result<QuotationDto>>;

public sealed class UpdateQuotationHandler(
    IRepository<Quotation> quotations, CustomerDirectory customers, IReadRepository<ItemCopy> items, PriceBook prices, TimeProvider clock)
    : ICommandHandler<UpdateQuotationCommand, Result<QuotationDto>>
{
    public async ValueTask<Result<QuotationDto>> Handle(UpdateQuotationCommand command, CancellationToken ct)
    {
        var b = command.Body;
        var company = command.Company.Trim().ToUpperInvariant();
        if (await SalesChecks.CheckAsync<QuotationDto>(customers, items, b.Customer, b.Lines.Select(l => l.Item ?? ""), ct) is { } refusal) return refusal;
        if (await quotations.FirstOrDefaultAsync(new QuotationSpec(company, command.Id), ct) is not { } current) return Result<QuotationDto>.NotFound("There is no such quotation.");

        var list = await prices.ListForAsync(company, b.Customer, b.PriceList, current.Currency, ct);
        if (!list.IsSuccess) return list.As<PriceList, QuotationDto>();
        var priced = PriceBook.Price(b.Lines, list.Value, b.QuotationDate);
        if (!priced.IsSuccess) return priced.As<IReadOnlyList<PricedLine>, QuotationDto>();
        return await QuotationChange.RunAsync(quotations, clock, company, command.Id, command.Version,
            q => q.Update(b.Customer, list.Value?.Code, b.QuotationDate, b.ValidUntil, b.Reference, b.Notes, priced.Value), ct);
    }
}

/// <summary>Removes a draft that was never sent. A numbered quotation is declined instead: its number stays used.</summary>
public sealed record DeleteQuotationCommand(string Company, int Id, int Version) : ICommand<Result>;

public sealed class DeleteQuotationHandler(IRepository<Quotation> quotations) : ICommandHandler<DeleteQuotationCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteQuotationCommand command, CancellationToken ct)
    {
        if (await quotations.FirstOrDefaultAsync(new QuotationSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct) is not { } q)
            return Result.NotFound("There is no such quotation.");
        if (q.Version != command.Version) return Result.Conflict(Stale.Message("The quotation"));
        if (q.Status != QuotationStatus.Draft || q.Number is not null) return Result.Conflict("Only a draft that was never sent is removed; decline the quotation instead.");
        await quotations.DeleteAsync(q, ct);
        return Result.Success();
    }
}

public sealed record SendQuotationCommand(string Company, int Id, int Version) : ICommand<Result<QuotationDto>>;

/// <summary>Sends a quotation to the customer. The first time, it takes its number, inside the transaction that saves it.</summary>
public sealed class SendQuotationHandler(
    IRepository<Quotation> quotations, CustomerDirectory customers, IReadRepository<ItemCopy> items, ISalesNumbers numbers, ITransactions transactions, TimeProvider clock)
    : ICommandHandler<SendQuotationCommand, Result<QuotationDto>>
{
    public async ValueTask<Result<QuotationDto>> Handle(SendQuotationCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        if (await quotations.FirstOrDefaultAsync(new QuotationSpec(company, command.Id), ct) is not { } peek)
            return Result<QuotationDto>.NotFound("There is no such quotation.");
        if (await SalesChecks.CheckAsync<QuotationDto>(customers, items, peek.CustomerCode, peek.Lines.Select(l => l.ItemCode), ct) is { } refusal) return refusal;

        var now = clock.GetUtcNow();
        await numbers.EnsureAsync(company, SalesDocumentTypes.Quotation, now.Year, ct);
        return await transactions.RunAsync<Result<QuotationDto>>(async token =>
        {
            if (await quotations.FirstOrDefaultAsync(new QuotationSpec(company, command.Id), token) is not { } q)
                return Result<QuotationDto>.NotFound("There is no such quotation.");
            if (q.Version != command.Version) return Result<QuotationDto>.Conflict(Stale.Message("The quotation"));

            var number = q.NeedsNumber ? await numbers.NextAsync(company, SalesDocumentTypes.Quotation, DateOnly.FromDateTime(now.UtcDateTime), token) : null;
            q.Send(number, Today.Of(clock));
            await quotations.UpdateAsync(q, token);
            return QuotationDto.From(q, Today.Of(clock));
        }, ct);
    }
}

public sealed record ReopenQuotationCommand(string Company, int Id, int Version) : ICommand<Result<QuotationDto>>;
public sealed record AcceptQuotationCommand(string Company, int Id, int Version) : ICommand<Result<QuotationDto>>;
public sealed record DeclineQuotationCommand(string Company, int Id, int Version) : ICommand<Result<QuotationDto>>;

public sealed class ReopenQuotationHandler(IRepository<Quotation> quotations, TimeProvider clock) : ICommandHandler<ReopenQuotationCommand, Result<QuotationDto>>
{
    public ValueTask<Result<QuotationDto>> Handle(ReopenQuotationCommand command, CancellationToken ct) =>
        QuotationChange.RunAsync(quotations, clock, command.Company, command.Id, command.Version, q => q.Reopen(), ct);
}

public sealed class AcceptQuotationHandler(IRepository<Quotation> quotations, TimeProvider clock) : ICommandHandler<AcceptQuotationCommand, Result<QuotationDto>>
{
    public ValueTask<Result<QuotationDto>> Handle(AcceptQuotationCommand command, CancellationToken ct) =>
        QuotationChange.RunAsync(quotations, clock, command.Company, command.Id, command.Version, q => q.Accept(Today.Of(clock)), ct);
}

public sealed class DeclineQuotationHandler(IRepository<Quotation> quotations, TimeProvider clock) : ICommandHandler<DeclineQuotationCommand, Result<QuotationDto>>
{
    public ValueTask<Result<QuotationDto>> Handle(DeclineQuotationCommand command, CancellationToken ct) =>
        QuotationChange.RunAsync(quotations, clock, command.Company, command.Id, command.Version, q => q.Decline(), ct);
}

/// <summary>
/// Makes a sent or accepted quotation into a draft sales order with the same customer, price list and lines, and marks the
/// quotation converted, in one transaction. The order is a draft: it is written, submitted and approved like any other.
/// </summary>
public sealed record ConvertQuotationCommand(string Company, int Id, int Version) : ICommand<Result<OrderDto>>;

public sealed class ConvertQuotationHandler(
    IRepository<Quotation> quotations, IRepository<SalesOrder> orders, CompanyDirectory companies, CustomerDirectory customers, IReadRepository<ItemCopy> items,
    ITransactions transactions, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<ConvertQuotationCommand, Result<OrderDto>>
{
    public async ValueTask<Result<OrderDto>> Handle(ConvertQuotationCommand command, CancellationToken ct)
    {
        var companyCode = command.Company.Trim().ToUpperInvariant();
        if (await quotations.FirstOrDefaultAsync(new QuotationSpec(companyCode, command.Id), ct) is not { } peek)
            return Result<OrderDto>.NotFound("There is no such quotation.");
        var company = await companies.FindAsync(companyCode, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, OrderDto>();
        if (!company.Value.IsActive) return Result<OrderDto>.Invalid(new ValidationError("company", $"The company {company.Value.Code} is not active."));
        if (await SalesChecks.CheckAsync<OrderDto>(customers, items, peek.CustomerCode, peek.Lines.Select(l => l.ItemCode), ct) is { } refusal) return refusal;

        return await transactions.RunAsync<Result<OrderDto>>(async token =>
        {
            if (await quotations.FirstOrDefaultAsync(new QuotationSpec(companyCode, command.Id), token) is not { } q)
                return Result<OrderDto>.NotFound("There is no such quotation.");
            if (q.Version != command.Version) return Result<OrderDto>.Conflict(Stale.Message("The quotation"));
            var today = Today.Of(clock);

            // The quotation's date and prices carry over as they were offered: no new price lookup.
            var order = SalesOrder.Create(q.CompanyCode, q.CustomerCode, q.Currency, q.PriceListCode, q.Number, today, null, q.Reference, q.Notes,
                [.. q.Lines.OrderBy(l => l.LineNumber).Select(l => new PricedLine(null, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, l.ListPrice, l.OverrideReason))],
                access.UserId ?? "", clock.GetUtcNow());
            q.Convert(today, 0);
            await orders.AddAsync(order, token);
            q.LinkOrder(order.Id);
            await quotations.UpdateAsync(q, token);
            return OrderDto.From(order);
        }, ct);
    }
}

internal static class QuotationChange
{
    public static async ValueTask<Result<QuotationDto>> RunAsync(
        IRepository<Quotation> quotations, TimeProvider clock, string company, int id, int version, Action<Quotation> change, CancellationToken ct)
    {
        if (await quotations.FirstOrDefaultAsync(new QuotationSpec(company.Trim().ToUpperInvariant(), id), ct) is not { } q)
            return Result<QuotationDto>.NotFound("There is no such quotation.");
        if (q.Version != version) return Result<QuotationDto>.Conflict(Stale.Message("The quotation"));

        change(q);
        await quotations.UpdateAsync(q, ct);
        return QuotationDto.From(q, Today.Of(clock));
    }
}
