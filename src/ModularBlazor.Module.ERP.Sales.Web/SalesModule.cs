using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.Sales.Web.Configurations;

namespace ModularBlazor.Module.ERP.Sales.Web;

public sealed class SalesModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-sales", "Sales", "0.2.0", "erp-sales")
    {
        Description = "ERP sales: sales orders to customers with an approval limit per user, revisions, and the status as goods arrive.",
        DefaultSettings = new Dictionary<string, string?> { ["Sales:ApiBaseUrl"] = "" },
        Permissions = SalesPermissions.All,
        Subscriptions = SalesEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
