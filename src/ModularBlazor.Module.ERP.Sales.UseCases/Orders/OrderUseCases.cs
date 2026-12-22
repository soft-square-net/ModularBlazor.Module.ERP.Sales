using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Quotations;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Companies;
using ModularBlazor.Module.ERP.Sales.UseCases.Parties;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Orders;

public sealed record OrderLineDto(
    int LineNumber, string ItemCode, string? Description, decimal Quantity, decimal UnitPrice, decimal? ListPrice, string? OverrideReason, decimal Total, decimal DeliveredQuantity, decimal InvoicedQuantity)
{
    public static OrderLineDto From(SalesOrderLine l) => new(l.LineNumber, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, l.ListPrice, l.OverrideReason, l.Total, l.DeliveredQuantity, l.InvoicedQuantity);
}

public sealed record OrderSummaryDto(
    int Id, string? Number, int Revision, OrderStatus Status, string CustomerCode, DateOnly OrderDate, decimal Total, string Currency)
{
    public static OrderSummaryDto From(SalesOrder o) => new(o.Id, o.Number, o.Revision, o.Status, o.CustomerCode, o.OrderDate, o.Total, o.Currency);
}

public sealed record OrderDto(
    int Id, string CompanyCode, string? Number, int Revision, OrderStatus Status, string CustomerCode, string Currency, string? PriceListCode, string? QuotationNumber,
    DateOnly OrderDate, DateOnly? PromisedDate, string? Reference, string? Notes, string? ReturnReason, string CreatedBy, string? ApprovedBy, DateTimeOffset? ApprovedAt,
    decimal Total, int Version, IReadOnlyList<OrderLineDto> Lines)
{
    public static OrderDto From(SalesOrder o) => new(
        o.Id, o.CompanyCode, o.Number, o.Revision, o.Status, o.CustomerCode, o.Currency, o.PriceListCode, o.QuotationNumber, o.OrderDate, o.PromisedDate, o.Reference,
        o.Notes, o.ReturnReason, o.CreatedBy, o.ApprovedBy, o.ApprovedAt, o.Total, o.Version, [.. o.Lines.OrderBy(l => l.LineNumber).Select(OrderLineDto.From)]);
}

public sealed record OrderPageDto(IReadOnlyList<OrderSummaryDto> Items, int Total);

public sealed record ListOrdersQuery(string Company, OrderStatus? Status, string? Customer, int Skip, int Take) : IQuery<Result<OrderPageDto>>;

public sealed class ListOrdersHandler(IReadRepository<SalesOrder> orders) : IQueryHandler<ListOrdersQuery, Result<OrderPageDto>>
{
    public const int MaxTake = 100;

    public async ValueTask<Result<OrderPageDto>> Handle(ListOrdersQuery query, CancellationToken ct)
    {
        var company = query.Company.Trim().ToUpperInvariant();
        var customer = string.IsNullOrWhiteSpace(query.Customer) ? null : query.Customer.Trim().ToUpperInvariant();
        var page = await orders.ListAsync(new SalesOrderPageSpec(company, query.Status, customer, Math.Max(query.Skip, 0), Math.Clamp(query.Take, 1, MaxTake)), ct);
        return new OrderPageDto([.. page.Select(OrderSummaryDto.From)], await orders.CountAsync(new SalesOrderCountSpec(company, query.Status, customer), ct));
    }
}

public sealed record GetOrderQuery(string Company, int Id) : IQuery<Result<OrderDto>>;

public sealed class GetOrderHandler(IReadRepository<SalesOrder> orders) : IQueryHandler<GetOrderQuery, Result<OrderDto>>
{
    public async ValueTask<Result<OrderDto>> Handle(GetOrderQuery query, CancellationToken ct) =>
        await orders.FirstOrDefaultAsync(new SalesOrderSpec(query.Company.Trim().ToUpperInvariant(), query.Id), ct) is { } order
            ? OrderDto.From(order)
            : Result<OrderDto>.NotFound("There is no such order.");
}

/// <summary>What a document must name that exists: an active customer and active items.</summary>
internal static class SalesChecks
{
    /// <summary>Null when everything checks out, else the invalid result.</summary>
    public static async Task<Result<T>?> CheckAsync<T>(
        CustomerDirectory customers, IReadRepository<ItemCopy> items, string customer, IEnumerable<string> itemCodes, CancellationToken ct)
    {
        var found = await customers.FindAsync(customer, ct);
        if (!found.IsSuccess) return found.As<PartyCopy, T>();
        if (!found.Value.IsCustomer) return Result<T>.Invalid(new ValidationError("customer", $"{found.Value.Code} is not a customer."));
        if (!found.Value.IsActive) return Result<T>.Invalid(new ValidationError("customer", $"The customer {found.Value.Code} is not active."));

        var codes = itemCodes.Select(c => c.Trim().ToUpperInvariant()).Distinct().ToList();
        var known = (await items.ListAsync(new ItemCopiesByCodesSpec(codes), ct)).ToDictionary(i => i.Code);
        foreach (var code in codes)
        {
            if (!known.TryGetValue(code, out var item)) return Result<T>.Invalid(new ValidationError("item", $"There is no item {code}."));
            if (!item.IsActive) return Result<T>.Invalid(new ValidationError("item", $"The item {code} is not active."));
        }
        return null;
    }
}

public sealed record OrderBody(string Customer, string? PriceList, DateOnly OrderDate, DateOnly? PromisedDate, string? Reference, string? Notes, IReadOnlyList<SalesLineInput> Lines);

public sealed record CreateOrderCommand(string Company, OrderBody Body) : ICommand<Result<OrderDto>>;

public sealed class CreateOrderHandler(
    IRepository<SalesOrder> orders, CompanyDirectory companies, CustomerDirectory customers, IReadRepository<ItemCopy> items, PriceBook prices, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateOrderCommand, Result<OrderDto>>
{
    public async ValueTask<Result<OrderDto>> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, OrderDto>();
        if (!company.Value.IsActive) return Result<OrderDto>.Invalid(new ValidationError("company", $"The company {company.Value.Code} is not active."));

        var b = command.Body;
        if (await SalesChecks.CheckAsync<OrderDto>(customers, items, b.Customer, b.Lines.Select(l => l.Item ?? ""), ct) is { } refusal) return refusal;
        var list = await prices.ListForAsync(company.Value.Code, b.Customer, b.PriceList, company.Value.BaseCurrency, ct);
        if (!list.IsSuccess) return list.As<Core.PriceListAggregate.PriceList, OrderDto>();
        var priced = PriceBook.Price(b.Lines, list.Value, b.OrderDate);
        if (!priced.IsSuccess) return priced.As<IReadOnlyList<PricedLine>, OrderDto>();

        var order = SalesOrder.Create(company.Value.Code, b.Customer, company.Value.BaseCurrency, list.Value?.Code, null, b.OrderDate, b.PromisedDate, b.Reference, b.Notes,
            priced.Value, access.UserId ?? "", clock.GetUtcNow());
        await orders.AddAsync(order, ct);
        return OrderDto.From(order);
    }
}

public sealed record UpdateOrderCommand(string Company, int Id, int Version, OrderBody Body) : ICommand<Result<OrderDto>>;

public sealed class UpdateOrderHandler(
    IRepository<SalesOrder> orders, CustomerDirectory customers, IReadRepository<ItemCopy> items, PriceBook prices, IIntegrationEvents events)
    : ICommandHandler<UpdateOrderCommand, Result<OrderDto>>
{
    public async ValueTask<Result<OrderDto>> Handle(UpdateOrderCommand command, CancellationToken ct)
    {
        var b = command.Body;
        var company = command.Company.Trim().ToUpperInvariant();
        if (await SalesChecks.CheckAsync<OrderDto>(customers, items, b.Customer, b.Lines.Select(l => l.Item ?? ""), ct) is { } refusal) return refusal;
        if (await orders.FirstOrDefaultAsync(new SalesOrderSpec(company, command.Id), ct) is not { } current) return Result<OrderDto>.NotFound("There is no such order.");

        var list = await prices.ListForAsync(company, b.Customer, b.PriceList, current.Currency, ct);
        if (!list.IsSuccess) return list.As<Core.PriceListAggregate.PriceList, OrderDto>();
        var priced = PriceBook.Price(b.Lines, list.Value, b.OrderDate);
        if (!priced.IsSuccess) return priced.As<IReadOnlyList<PricedLine>, OrderDto>();
        return await OrderChange.RunAsync(orders, events, company, command.Id, command.Version,
            o => o.Update(b.Customer, list.Value?.Code, b.OrderDate, b.PromisedDate, b.Reference, b.Notes, priced.Value), ct);
    }
}

/// <summary>Removes a draft that was never submitted. A numbered order is cancelled instead: its number stays used.</summary>
public sealed record DeleteOrderCommand(string Company, int Id, int Version) : ICommand<Result>;

public sealed class DeleteOrderHandler(IRepository<SalesOrder> orders) : ICommandHandler<DeleteOrderCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteOrderCommand command, CancellationToken ct)
    {
        if (await orders.FirstOrDefaultAsync(new SalesOrderSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct) is not { } order)
            return Result.NotFound("There is no such order.");
        if (order.Version != command.Version) return Result.Conflict(Stale.Message("The order"));
        if (order.Status != OrderStatus.Draft || order.Number is not null) return Result.Conflict("Only a draft that was never submitted is removed; cancel the order instead.");
        await orders.DeleteAsync(order, ct);
        return Result.Success();
    }
}

public sealed record SubmitOrderCommand(string Company, int Id, int Version) : ICommand<Result<OrderDto>>;

/// <summary>Submits an order for approval. The first time, it takes its number, inside the transaction that saves it.</summary>
public sealed class SubmitOrderHandler(
    IRepository<SalesOrder> orders, CustomerDirectory customers, IReadRepository<ItemCopy> items, ISalesNumbers numbers, ITransactions transactions,
    IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<SubmitOrderCommand, Result<OrderDto>>
{
    public async ValueTask<Result<OrderDto>> Handle(SubmitOrderCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        if (await orders.FirstOrDefaultAsync(new SalesOrderSpec(company, command.Id), ct) is not { } peek)
            return Result<OrderDto>.NotFound("There is no such order.");
        if (await SalesChecks.CheckAsync<OrderDto>(customers, items, peek.CustomerCode, peek.Lines.Select(l => l.ItemCode), ct) is { } refusal) return refusal;

        var now = clock.GetUtcNow();
        await numbers.EnsureAsync(company, SalesDocumentTypes.Order, now.Year, ct);
        return await transactions.RunAsync<Result<OrderDto>>(async token =>
        {
            if (await orders.FirstOrDefaultAsync(new SalesOrderSpec(company, command.Id), token) is not { } order)
                return Result<OrderDto>.NotFound("There is no such order.");
            if (order.Version != command.Version) return Result<OrderDto>.Conflict(Stale.Message("The order"));

            var number = order.NeedsNumber ? await numbers.NextAsync(company, SalesDocumentTypes.Order, DateOnly.FromDateTime(now.UtcDateTime), token) : null;
            order.Submit(number);
            OrderEvents.Publish(events, order);
            await orders.UpdateAsync(order, token);
            return OrderDto.From(order);
        }, ct);
    }
}

/// <summary>
/// Approves a submitted order. The approver's limit is the one set for them, else the company's default; no limit means
/// any order. The limit is read here, never sent.
/// </summary>
public sealed record ApproveOrderCommand(string Company, int Id, int Version) : ICommand<Result<OrderDto>>;

public sealed class ApproveOrderHandler(
    IRepository<SalesOrder> orders, IReadRepository<ApprovalLimit> limits, IReadRepository<SalesSettings> settings, CreditCheck credit, IAccessScopes access,
    IIntegrationEvents events, TimeProvider clock, IReadRepository<Quotation> quotations)
    : ICommandHandler<ApproveOrderCommand, Result<OrderDto>>
{
    public async ValueTask<Result<OrderDto>> Handle(ApproveOrderCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        // The credit limit is checked on an order that could be approved; the order's own rules then speak for the rest.
        if (await orders.FirstOrDefaultAsync(new SalesOrderSpec(company, command.Id), ct) is { Status: OrderStatus.Submitted } submitted && submitted.Version == command.Version
            && await credit.CheckAsync(submitted, ct) is { IsSuccess: false } refused)
            return refused.Status == ResultStatus.Unavailable ? Result<OrderDto>.Unavailable(refused.Errors.ToArray()) : Result<OrderDto>.Conflict(refused.Errors.ToArray());

        var user = access.UserId ?? "";
        var own = await limits.FirstOrDefaultAsync(new ApprovalLimitOfUserSpec(company, user), ct);
        var limit = own is not null ? own.Limit : (await settings.FirstOrDefaultAsync(new SalesSettingsSpec(company), ct))?.DefaultApprovalLimit;
        var approved = await OrderChange.RunAsync(orders, events, company, command.Id, command.Version, o => o.Approve(user, limit, clock.GetUtcNow()), ct,
            (o, token) => CrmOrderFollow.PublishIfFromCrmAsync(quotations, events, o, token));
        return approved;
    }
}

public sealed record ReturnOrderCommand(string Company, int Id, int Version, string? Reason) : ICommand<Result<OrderDto>>;
public sealed record ReviseOrderCommand(string Company, int Id, int Version) : ICommand<Result<OrderDto>>;
public sealed record CancelOrderCommand(string Company, int Id, int Version) : ICommand<Result<OrderDto>>;
public sealed record CloseOrderCommand(string Company, int Id, int Version) : ICommand<Result<OrderDto>>;

public sealed class ReturnOrderHandler(IRepository<SalesOrder> orders, IIntegrationEvents events) : ICommandHandler<ReturnOrderCommand, Result<OrderDto>>
{
    public ValueTask<Result<OrderDto>> Handle(ReturnOrderCommand command, CancellationToken ct) =>
        OrderChange.RunAsync(orders, events, command.Company, command.Id, command.Version, o => o.Return(command.Reason), ct);
}

public sealed class ReviseOrderHandler(IRepository<SalesOrder> orders, IIntegrationEvents events) : ICommandHandler<ReviseOrderCommand, Result<OrderDto>>
{
    public ValueTask<Result<OrderDto>> Handle(ReviseOrderCommand command, CancellationToken ct) =>
        OrderChange.RunAsync(orders, events, command.Company, command.Id, command.Version, o => o.Revise(), ct);
}

public sealed class CancelOrderHandler(IRepository<SalesOrder> orders, IIntegrationEvents events) : ICommandHandler<CancelOrderCommand, Result<OrderDto>>
{
    public ValueTask<Result<OrderDto>> Handle(CancelOrderCommand command, CancellationToken ct) =>
        OrderChange.RunAsync(orders, events, command.Company, command.Id, command.Version, o => o.Cancel(), ct);
}

public sealed class CloseOrderHandler(IRepository<SalesOrder> orders, IIntegrationEvents events) : ICommandHandler<CloseOrderCommand, Result<OrderDto>>
{
    public ValueTask<Result<OrderDto>> Handle(CloseOrderCommand command, CancellationToken ct) =>
        OrderChange.RunAsync(orders, events, command.Company, command.Id, command.Version, o => o.Close(), ct);
}

/// <summary>Finds an order, checks its version, changes it, publishes it (once it has a number) and saves: the same for every change.</summary>
internal static class OrderChange
{
    public static async ValueTask<Result<OrderDto>> RunAsync(
        IRepository<SalesOrder> orders, IIntegrationEvents events, string company, int id, int version, Action<SalesOrder> change, CancellationToken ct,
        Func<SalesOrder, CancellationToken, Task>? beforeSave = null)
    {
        if (await orders.FirstOrDefaultAsync(new SalesOrderSpec(company.Trim().ToUpperInvariant(), id), ct) is not { } order)
            return Result<OrderDto>.NotFound("There is no such order.");
        if (order.Version != version) return Result<OrderDto>.Conflict(Stale.Message("The order"));

        change(order);
        OrderEvents.Publish(events, order);
        // Events are written with the save below (the repository saves on update): anything to publish must be published before it.
        if (beforeSave is not null) await beforeSave(order, ct);
        await orders.UpdateAsync(order, ct);
        return OrderDto.From(order);
    }
}

internal static class OrderEvents
{
    public static void Publish(IIntegrationEvents events, SalesOrder o)
    {
        if (o.Number is null) return; // a draft nobody saw is not news
        events.Publish(
            SalesEvents.OrderChanged,
            new OrderChanged(o.CompanyCode, o.Number, o.Revision, o.Status.ToString(), o.CustomerCode, o.Currency, o.OrderDate, o.PromisedDate, o.Total,
                [.. o.Lines.OrderBy(l => l.LineNumber).Select(l => new OrderLineChanged(l.LineNumber, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, l.DeliveredQuantity, l.InvoicedQuantity))],
                o.Version),
            $"order:{o.CompanyCode}:{o.Number}");
    }
}
