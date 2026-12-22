namespace ModularBlazor.Module.ERP.Sales.UseCases;

/// <summary>
/// The module's integration events. Each carries the whole record. Never change a published version's data: add a
/// <c>v2</c> next to it.
/// </summary>
public static class SalesEvents
{
    public const string OrderChanged = "erp-sales.order-changed.v1";
    public const string SettingsChanged = "erp-sales.settings-changed.v1";

    /// <summary>Inventory's deliveries against sales orders (a reversal has negative quantities), to follow what was delivered.</summary>
    public const string OrderDelivery = "erp-inventory.order-delivery.v1";

    /// <summary>Finance's posted invoices of delivered goods, to follow what was invoiced.</summary>
    public const string OrderInvoiced = "erp-finance.order-invoiced.v1";

    /// <summary>MasterData's companies, items and parties, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";
    public const string ItemChanged = "erp-masterdata.item-changed.v1";
    public const string PartyChanged = "erp-masterdata.party-changed.v1";

    /// <summary>CRM asks for a draft quotation for an opportunity (see <see cref="Quotations.QuotationRequested"/>).</summary>
    public const string QuotationRequested = "erp-crm.quotation-requested.v1";

    /// <summary>Published once for each request: the draft was made, or the reason it was not (see <see cref="Quotations.QuotationAnswered"/>).</summary>
    public const string QuotationAnswered = "erp-sales.quotation-answered.v1";

    /// <summary>Published when the order made from a requested quotation is approved (see <see cref="Quotations.QuotationOrderApproved"/>). CRM marks the opportunity won.</summary>
    public const string QuotationOrderApproved = "erp-sales.quotation-order-approved.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, ItemChanged, PartyChanged, OrderDelivery, OrderInvoiced, QuotationRequested];
}

public sealed record OrderLineChanged(int LineNumber, string ItemCode, string? Description, decimal Quantity, decimal UnitPrice, decimal DeliveredQuantity = 0m, decimal InvoicedQuantity = 0m);

/// <summary>
/// A sales order changed (every change after its first submission, and every delivery against it). Inventory delivers against
/// the approved ones; Finance will invoice them (a later slice). Status is "Draft", "Submitted", "Approved", "Closed" or "Cancelled".
/// </summary>
public sealed record OrderChanged(
    string CompanyCode, string Number, int Revision, string Status, string CustomerCode, string Currency, DateOnly OrderDate, DateOnly? PromisedDate,
    decimal Total, IReadOnlyList<OrderLineChanged> Lines, int Version);

public sealed record SettingsChanged(string CompanyCode, decimal? DefaultApprovalLimit, int Version);
