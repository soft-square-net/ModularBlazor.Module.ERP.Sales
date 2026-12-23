using Carter;
using ModularBlazor.Module.ERP.Sales.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Sales.Web;

public sealed class SalesRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details for domain rules and lost races, on the module's own groups (module code, unloads with it).
        // One tag keeps one typed client (SalesClient) for the module.
        OrderEndpoints.Map(app.MapGroup("/orders").WithTags("Sales").AddEndpointFilter<SalesProblemsFilter>());
        QuotationEndpoints.Map(app.MapGroup("/quotations").WithTags("Sales").AddEndpointFilter<SalesProblemsFilter>());
        PriceListEndpoints.Map(app.MapGroup("/price-lists").WithTags("Sales").AddEndpointFilter<SalesProblemsFilter>());
        CustomerEndpoints.Map(app.MapGroup("/customers").WithTags("Sales").AddEndpointFilter<SalesProblemsFilter>());
        SettingsEndpoints.Map(app.MapGroup("/settings").WithTags("Sales").AddEndpointFilter<SalesProblemsFilter>());
        ReplayEndpoints.Map(app.MapGroup("/replay").WithTags("Sales").AddEndpointFilter<SalesProblemsFilter>());
        ItemEndpoints.Map(app.MapGroup("/items").WithTags("Sales").AddEndpointFilter<SalesProblemsFilter>());
    }
}
