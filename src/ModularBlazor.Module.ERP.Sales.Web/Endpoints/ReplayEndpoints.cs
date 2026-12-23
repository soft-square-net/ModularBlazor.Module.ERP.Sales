using ModularBlazor.Module.ERP.Sales.UseCases.Orders;

namespace ModularBlazor.Module.ERP.Sales.Web.Endpoints;

public static class ReplayEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapPost("/{company}", ReplayAsync).RequirePermission(SalesPermissions.Replay).WithName("Sales_ReplayEvents");

    /// <summary>
    /// Sends the company's orders' events again (order changed), by page: send the returned <c>next</c> as <c>after</c> until it is null.
    /// Safe to repeat: receivers take a newer version only.
    /// </summary>
    private static async Task<Results<Ok<ReplayEventsResult>, ProblemHttpResult>> ReplayAsync(
        string company, ISender sender, CancellationToken ct, int after = 0, int take = ReplayEventsHandler.DefaultTake) =>
        (await sender.Send(new ReplayEventsCommand(company, after, take), ct)).ToOkResult();
}
