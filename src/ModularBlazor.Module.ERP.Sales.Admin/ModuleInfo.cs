using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-sales.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "Sales", Layout = "default", RoutePrefixes = new[] { "erp-sales" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.Sales.Client" }, Styles = new[] { "erp-sales.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("sales", "Sales", Icon = "shopping_cart", Order = 53)]
[assembly: MenuLink("erp-sales-quotations", "Quotations", "erp-sales/quotations", Parent = "sales", Order = 1)]
[assembly: MenuLink("erp-sales-orders", "Sales orders", "erp-sales/orders", Parent = "sales", Order = 2)]
[assembly: MenuLink("erp-sales-prices", "Price lists", "erp-sales/price-lists", Parent = "sales", Order = 3)]
[assembly: MenuLink("erp-sales-settings", "Sales settings", "erp-sales/settings", Parent = "sales", Order = 4)]
