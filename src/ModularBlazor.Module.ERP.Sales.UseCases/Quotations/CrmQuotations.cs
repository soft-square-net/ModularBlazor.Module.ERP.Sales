using soft.square.net.WebApi.Contracts.Messaging;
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

/// <summary>
/// This module's copy of <c>erp-crm.quotation-requested.v1</c>: a won-to-be deal wants a quotation. <c>Key</c> is the opportunity's identity, kept in the quotation's reference so
/// asking twice makes one quotation. The line is one item at the agreed unit price.
/// </summary>
public sealed record QuotationRequested(
    Guid Key, string CompanyCode, string OpportunityNumber, string Title, string Customer, string Item, decimal Quantity, decimal UnitPrice, DateOnly ValidUntil, string? RequestedBy);

/// <summary><c>erp-sales.quotation-answered.v1</c>: the answer to one request. <c>Reason</c> says what was wrong when it was not made.</summary>
public sealed record QuotationAnswered(Guid Key, string CompanyCode, bool Accepted, string? Reason);

/// <summary><c>erp-sales.quotation-order-approved.v1</c>: the order made from the quotation (asked for by CRM) is approved.</summary>
public sealed record QuotationOrderApproved(Guid Key, string CompanyCode, int QuotationId, string? QuotationNumber, string? OrderNumber);

/// <summary>What ties a quotation to the CRM request it came from.</summary>
public static class CrmReference
{
    public const string Prefix = "CRM:";

    public static string Of(Guid key) => Prefix + key.ToString("N");

    public static Guid? KeyOf(string? reference) =>
        reference is not null && reference.StartsWith(Prefix, StringComparison.Ordinal) && Guid.TryParseExact(reference[Prefix.Length..], "N", out var key) ? key : null;
}

/// <summary>
/// Makes the draft quotation CRM asked for (the customer and item must be known here, the price is the one agreed, the company's price list is looked at as for any quotation) and answers.
/// A request that arrives twice is answered again without a second quotation. The platform saves with the inbox row, so it never saves. A customer MasterData made a moment ago may not
/// have reached this module yet: the answer then says so, and CRM asks again.
/// </summary>
public sealed class QuotationRequestedHandler(
    IRepository<Quotation> quotations, CompanyDirectory companies, CustomerDirectory customers, IReadRepository<ItemCopy> items, PriceBook prices, IIntegrationEvents events, TimeProvider clock)
    : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var request = envelope.DataAs<QuotationRequested>();
        var code = request.CompanyCode.Trim().ToUpperInvariant();
        var reference = CrmReference.Of(request.Key);
        if (await quotations.FirstOrDefaultAsync(new QuotationByReferenceSpec(code, reference), ct) is not null)
        {
            Answer(request, true, null);
            return;
        }

        var (made, reason) = await TryMakeAsync(request, code, reference, ct);
        if (made is not null) await quotations.AddAsync(made, ct);
        Answer(request, made is not null, reason);
    }

    private async Task<(Quotation? Quotation, string? Reason)> TryMakeAsync(QuotationRequested r, string code, string reference, CancellationToken ct)
    {
        try
        {
            var company = await companies.FindAsync(code, ct);
            if (!company.IsSuccess) return (null, First(company, $"There is no company {code}."));
            if (!company.Value.IsActive) return (null, $"The company {company.Value.Code} is not active.");
            if (await SalesChecks.CheckAsync<Quotation>(customers, items, r.Customer, [r.Item], ct) is { } refusal) return (null, First(refusal, "The customer or item is not usable."));

            var list = await prices.ListForAsync(company.Value.Code, r.Customer, null, company.Value.BaseCurrency, ct);
            if (!list.IsSuccess) return (null, First(list, "The price list could not be found."));
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            var priced = PriceBook.Price([new SalesLineInput(null, r.Item, r.Title, r.Quantity, r.UnitPrice, "Agreed in the CRM opportunity")], list.Value, today);
            if (!priced.IsSuccess) return (null, First(priced, "The line could not be priced."));

            var notes = $"From the CRM opportunity {r.OpportunityNumber}: {r.Title}";
            var quotation = Quotation.Create(company.Value.Code, r.Customer.Trim().ToUpperInvariant(), company.Value.BaseCurrency, list.Value?.Code, today, r.ValidUntil, reference,
                notes.Length > Quotation.TextMaxLength ? notes[..Quotation.TextMaxLength] : notes, priced.Value, string.IsNullOrWhiteSpace(r.RequestedBy) ? "crm" : r.RequestedBy, clock.GetUtcNow());
            return (quotation, null);
        }
        catch (DomainException e)
        {
            return (null, e.Message);
        }
    }

    /// <summary>The first thing a refused result says: an error, else the first field it found wrong.</summary>
    private static string First(Ardalis.Result.IResult result, string fallback) =>
        result.Errors.Concat(result.ValidationErrors.Select(v => v.ErrorMessage)).FirstOrDefault() ?? fallback;

    private void Answer(QuotationRequested r, bool accepted, string? reason) =>
        events.Publish(SalesEvents.QuotationAnswered, new QuotationAnswered(r.Key, r.CompanyCode.Trim().ToUpperInvariant(), accepted, reason), $"quotation-request:{r.Key:N}");
}

/// <summary>Tells CRM that the order made from one of its quotations was approved: the deal is won.</summary>
internal static class CrmOrderFollow
{
    public static async Task PublishIfFromCrmAsync(IReadRepository<Quotation> quotations, IIntegrationEvents events, SalesOrder order, CancellationToken ct)
    {
        if (order.Status != OrderStatus.Approved || order.QuotationNumber is null) return;
        if (await quotations.FirstOrDefaultAsync(new QuotationByNumberSpec(order.CompanyCode, order.QuotationNumber), ct) is not { } q || CrmReference.KeyOf(q.Reference) is not { } key) return;
        events.Publish(SalesEvents.QuotationOrderApproved, new QuotationOrderApproved(key, q.CompanyCode, q.Id, q.Number, order.Number), $"quotation-request:{key:N}");
    }
}
