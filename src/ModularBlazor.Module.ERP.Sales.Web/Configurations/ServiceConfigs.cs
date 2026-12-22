using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Sales.Infrastructure;
using ModularBlazor.Module.ERP.Sales.UseCases;
using ModularBlazor.Module.ERP.Sales.UseCases.Companies;
using ModularBlazor.Module.ERP.Sales.UseCases.Items;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Parties;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;
using ModularBlazor.Module.ERP.Sales.UseCases.Quotations;

namespace ModularBlazor.Module.ERP.Sales.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<SalesOptions>(settings.GetSection("Sales"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.AddScoped<CustomerDirectory>();
        services.AddScoped<PriceBook>();
        services.AddScoped<CreditCheck>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(SalesEvents.CompanyChanged);
        services.AddIntegrationHandler<PartyChangedHandler>(SalesEvents.PartyChanged);
        services.AddIntegrationHandler<ItemChangedHandler>(SalesEvents.ItemChanged);
        services.AddIntegrationHandler<OrderDeliveryHandler>(SalesEvents.OrderDelivery);
        services.AddIntegrationHandler<OrderInvoicedHandler>(SalesEvents.OrderInvoiced);
        services.AddIntegrationHandler<QuotationRequestedHandler>(SalesEvents.QuotationRequested);

        services.AddMediatorSourceGen();
        return services;
    }
}
