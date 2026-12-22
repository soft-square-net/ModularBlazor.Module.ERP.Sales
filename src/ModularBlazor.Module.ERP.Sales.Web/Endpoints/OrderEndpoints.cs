using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;

namespace ModularBlazor.Module.ERP.Sales.Web.Endpoints;

/// <summary>Sales orders: write, submit, approve (within the caller's limit), revise, cancel, close.</summary>
public static class OrderEndpoints
{
    public sealed record OrderEdit(string Customer, string? PriceList, DateOnly OrderDate, DateOnly? PromisedDate, string? Reference, string? Notes, IReadOnlyList<SalesLineInput> Lines);

    public sealed record OrderVersion(int Version);

    public sealed record OrderReturn(int Version, string? Reason);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(SalesPermissions.OrdersRead).WithName("Sales_ListOrders");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(SalesPermissions.OrdersRead).WithName("Sales_GetOrder");
        group.MapPost("/{company}", CreateAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_CreateOrder");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_UpdateOrder");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_DeleteOrder");
        group.MapPost("/{company}/{id:int}/submit", SubmitAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_SubmitOrder");
        group.MapPost("/{company}/{id:int}/approve", ApproveAsync).RequirePermission(SalesPermissions.OrdersApprove).WithName("Sales_ApproveOrder");
        group.MapPost("/{company}/{id:int}/return", ReturnAsync).RequirePermission(SalesPermissions.OrdersApprove).WithName("Sales_ReturnOrder");
        group.MapPost("/{company}/{id:int}/revise", ReviseAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_ReviseOrder");
        group.MapPost("/{company}/{id:int}/cancel", CancelAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_CancelOrder");
        group.MapPost("/{company}/{id:int}/close", CloseAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_CloseOrder");
    }

    private static OrderBody Body(OrderEdit b) => new(b.Customer, b.PriceList, b.OrderDate, b.PromisedDate, b.Reference, b.Notes, b.Lines);

    private static async Task<Results<Ok<OrderPageDto>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, OrderStatus? status = null, string? customer = null, int skip = 0, int take = 20) =>
        (await sender.Send(new ListOrdersQuery(company, status, customer, skip, take), ct)).ToOkResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetOrderQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<OrderDto>, ProblemHttpResult>> CreateAsync(string company, OrderEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateOrderCommand(company, Body(b)), ct)).ToCreatedResult(o => $"orders/{company}/{o.Id}");

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> UpdateAsync(
        string company, int id, int version, OrderEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateOrderCommand(company, id, version, Body(b)), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, int version, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteOrderCommand(company, id, version), ct)).ToNoContentResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> SubmitAsync(string company, int id, OrderVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SubmitOrderCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> ApproveAsync(string company, int id, OrderVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ApproveOrderCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> ReturnAsync(string company, int id, OrderReturn b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReturnOrderCommand(company, id, b.Version, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> ReviseAsync(string company, int id, OrderVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReviseOrderCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> CancelAsync(string company, int id, OrderVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CancelOrderCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> CloseAsync(string company, int id, OrderVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CloseOrderCommand(company, id, b.Version), ct)).ToOkResult();
}
