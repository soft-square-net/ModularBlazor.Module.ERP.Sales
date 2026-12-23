namespace ModularBlazor.Module.ERP.Sales.UseCases;

public static class SalesPermissions
{
    public const string OrdersRead = "erp-sales.orders.read";
    public const string OrdersWrite = "erp-sales.orders.write";
    public const string OrdersApprove = "erp-sales.orders.approve";
    public const string QuotationsRead = "erp-sales.quotations.read";
    public const string QuotationsWrite = "erp-sales.quotations.write";
    public const string PricesRead = "erp-sales.prices.read";
    public const string PricesWrite = "erp-sales.prices.write";
    public const string SettingsRead = "erp-sales.settings.read";
    public const string SettingsWrite = "erp-sales.settings.write";
    public const string ItemsRead = "erp-sales.items.read";
    public const string ItemsSync = "erp-sales.items.sync";
    public const string Replay = "erp-sales.replay";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(OrdersRead, "View sales orders and customers"),
        new(OrdersWrite, "Write, submit, revise, cancel and close sales orders"),
        new(OrdersApprove, "Approve or send back submitted sales orders, up to the user's approval limit") { BlockedWhileActing = true },
        new(QuotationsRead, "View quotations"),
        new(QuotationsWrite, "Write, send, accept, decline and make quotations into orders"),
        new(PricesRead, "View price lists and which customers buy by which"),
        new(PricesWrite, "Change price lists and the list a customer buys by"),
        new(SettingsRead, "View a company's sales settings and approval limits"),
        new(SettingsWrite, "Change a company's sales settings and approval limits") { BlockedWhileActing = true },
        new(ItemsRead, "View the items orders are written for"),
        new(ItemsSync, "Bring in the items MasterData made before Sales was installed"),
        new(Replay, "Send the events of existing orders again, to bring a module that joined later up to date") { BlockedWhileActing = true }
    ];
}
