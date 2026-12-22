using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;
using ModularBlazor.Module.ERP.Sales.UseCases.Quotations;

namespace ModularBlazor.Module.ERP.Sales.Web.Endpoints;

/// <summary>Quotations: write, send, accept, decline, and make into a sales order.</summary>
public static class QuotationEndpoints
{
    public sealed record QuotationEdit(string Customer, string? PriceList, DateOnly QuotationDate, DateOnly ValidUntil, string? Reference, string? Notes, IReadOnlyList<SalesLineInput> Lines);

    public sealed record QuotationVersion(int Version);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(SalesPermissions.QuotationsRead).WithName("Sales_ListQuotations");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(SalesPermissions.QuotationsRead).WithName("Sales_GetQuotation");
        group.MapPost("/{company}", CreateAsync).RequirePermission(SalesPermissions.QuotationsWrite).WithName("Sales_CreateQuotation");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(SalesPermissions.QuotationsWrite).WithName("Sales_UpdateQuotation");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(SalesPermissions.QuotationsWrite).WithName("Sales_DeleteQuotation");
        group.MapPost("/{company}/{id:int}/send", SendAsync).RequirePermission(SalesPermissions.QuotationsWrite).WithName("Sales_SendQuotation");
        group.MapPost("/{company}/{id:int}/reopen", ReopenAsync).RequirePermission(SalesPermissions.QuotationsWrite).WithName("Sales_ReopenQuotation");
        group.MapPost("/{company}/{id:int}/accept", AcceptAsync).RequirePermission(SalesPermissions.QuotationsWrite).WithName("Sales_AcceptQuotation");
        group.MapPost("/{company}/{id:int}/decline", DeclineAsync).RequirePermission(SalesPermissions.QuotationsWrite).WithName("Sales_DeclineQuotation");
        group.MapPost("/{company}/{id:int}/convert", ConvertAsync).RequirePermission(SalesPermissions.OrdersWrite).WithName("Sales_ConvertQuotation");
    }

    private static QuotationBody Body(QuotationEdit b) => new(b.Customer, b.PriceList, b.QuotationDate, b.ValidUntil, b.Reference, b.Notes, b.Lines);

    private static async Task<Results<Ok<QuotationPageDto>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, QuotationStatus? status = null, string? customer = null, int skip = 0, int take = 20) =>
        (await sender.Send(new ListQuotationsQuery(company, status, customer, skip, take), ct)).ToOkResult();

    private static async Task<Results<Ok<QuotationDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetQuotationQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<QuotationDto>, ProblemHttpResult>> CreateAsync(string company, QuotationEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateQuotationCommand(company, Body(b)), ct)).ToCreatedResult(q => $"quotations/{company}/{q.Id}");

    private static async Task<Results<Ok<QuotationDto>, ProblemHttpResult>> UpdateAsync(
        string company, int id, int version, QuotationEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateQuotationCommand(company, id, version, Body(b)), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, int version, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteQuotationCommand(company, id, version), ct)).ToNoContentResult();

    private static async Task<Results<Ok<QuotationDto>, ProblemHttpResult>> SendAsync(string company, int id, QuotationVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SendQuotationCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<QuotationDto>, ProblemHttpResult>> ReopenAsync(string company, int id, QuotationVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReopenQuotationCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<QuotationDto>, ProblemHttpResult>> AcceptAsync(string company, int id, QuotationVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new AcceptQuotationCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<QuotationDto>, ProblemHttpResult>> DeclineAsync(string company, int id, QuotationVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeclineQuotationCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> ConvertAsync(string company, int id, QuotationVersion b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ConvertQuotationCommand(company, id, b.Version), ct)).ToOkResult();
}
