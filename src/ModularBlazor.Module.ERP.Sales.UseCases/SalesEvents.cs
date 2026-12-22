namespace ModularBlazor.Module.ERP.Sales.UseCases;

/// <summary>
/// The module's integration events. Each carries the whole record. Never change a published version's data: add a
/// <c>v2</c> next to it.
/// </summary>
public static class SalesEvents
{
    public const string OrderChanged = "erp-sales.order-changed.v1";
    public const string SettingsChanged = "erp-sales.settings-changed.v1";

    /// <summary>MasterData's companies, items and parties, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";
    public const string ItemChanged = "erp-masterdata.item-changed.v1";
    public const string PartyChanged = "erp-masterdata.party-changed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, ItemChanged, PartyChanged];
}

public sealed record OrderLineChanged(int LineNumber, string ItemCode, string? Description, decimal Quantity, decimal UnitPrice);

/// <summary>
/// A sales order changed (every change after its first submission). Inventory will deliver against the approved ones
/// and Finance will invoice them (later slices). Status is "Draft", "Submitted", "Approved", "Closed" or "Cancelled".
/// </summary>
public sealed record OrderChanged(
    string CompanyCode, string Number, int Revision, string Status, string CustomerCode, string Currency, DateOnly OrderDate, DateOnly? PromisedDate,
    decimal Total, IReadOnlyList<OrderLineChanged> Lines, int Version);

public sealed record SettingsChanged(string CompanyCode, decimal? DefaultApprovalLimit, int Version);
