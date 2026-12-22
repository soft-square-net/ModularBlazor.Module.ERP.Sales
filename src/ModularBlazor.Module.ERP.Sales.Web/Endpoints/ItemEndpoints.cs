using ModularBlazor.Module.ERP.Sales.UseCases.Items;

namespace ModularBlazor.Module.ERP.Sales.Web.Endpoints;

public static class ItemEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/", ListAsync).RequirePermission(SalesPermissions.ItemsRead).WithName("Sales_ListItems");
        group.MapPost("/sync", SyncAsync).RequirePermission(SalesPermissions.ItemsSync).WithName("Sales_SyncItems");
    }

    private static async Task<Results<Ok<SyncItemsResult>, ProblemHttpResult>> SyncAsync(ISender sender, CancellationToken ct) =>
        (await sender.Send(new SyncItemsCommand(), ct)).ToOkResult();

    private static async Task<Results<Ok<ItemPage>, ProblemHttpResult>> ListAsync(
        ISender sender, CancellationToken ct, string? search = null, bool stockableOnly = false, int page = 1, int pageSize = 20) =>
        (await sender.Send(new ListItemsQuery(search, stockableOnly, page, pageSize), ct)).ToOkResult();
}
