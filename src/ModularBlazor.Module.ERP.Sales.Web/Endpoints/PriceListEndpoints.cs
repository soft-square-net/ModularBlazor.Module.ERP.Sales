using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.PriceLists;

namespace ModularBlazor.Module.ERP.Sales.Web.Endpoints;

/// <summary>Price lists, and the list each customer buys by.</summary>
public static class PriceListEndpoints
{
    public sealed record PriceListEdit(string? NameEn, string? NameAr, bool IsActive, bool IsDefault, IReadOnlyList<PriceLineInput> Lines);

    public sealed record PriceListCreate(string Code, string? NameEn, string? NameAr, bool IsDefault, IReadOnlyList<PriceLineInput> Lines);

    public sealed record CustomerListEdit(string PriceList, int Version);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(SalesPermissions.PricesRead).WithName("Sales_ListPriceLists");
        group.MapGet("/{company}/{code}", GetAsync).RequirePermission(SalesPermissions.PricesRead).WithName("Sales_GetPriceList");
        group.MapPost("/{company}", CreateAsync).RequirePermission(SalesPermissions.PricesWrite).WithName("Sales_CreatePriceList");
        group.MapPut("/{company}/{code}", UpdateAsync).RequirePermission(SalesPermissions.PricesWrite).WithName("Sales_UpdatePriceList");
        group.MapGet("/{company}/customers", ListCustomersAsync).RequirePermission(SalesPermissions.PricesRead).WithName("Sales_ListCustomerPriceLists");
        group.MapPut("/{company}/customers/{customer}", SetCustomerAsync).RequirePermission(SalesPermissions.PricesWrite).WithName("Sales_SetCustomerPriceList");
        group.MapDelete("/{company}/customers/{customer}", RemoveCustomerAsync).RequirePermission(SalesPermissions.PricesWrite).WithName("Sales_RemoveCustomerPriceList");
    }

    private static async Task<Results<Ok<IReadOnlyList<PriceListSummaryDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListPriceListsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<PriceListDto>, ProblemHttpResult>> GetAsync(string company, string code, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetPriceListQuery(company, code), ct)).ToOkResult();

    private static async Task<Results<Created<PriceListDto>, ProblemHttpResult>> CreateAsync(string company, PriceListCreate b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreatePriceListCommand(company, b.Code, new PriceListBody(b.NameEn, b.NameAr, true, b.IsDefault, b.Lines)), ct))
            .ToCreatedResult(p => $"price-lists/{company}/{p.Code}");

    private static async Task<Results<Ok<PriceListDto>, ProblemHttpResult>> UpdateAsync(string company, string code, int version, PriceListEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdatePriceListCommand(company, code, version, new PriceListBody(b.NameEn, b.NameAr, b.IsActive, b.IsDefault, b.Lines)), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<CustomerPriceListDto>>, ProblemHttpResult>> ListCustomersAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListCustomerPriceListsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<CustomerPriceListDto>, ProblemHttpResult>> SetCustomerAsync(
        string company, string customer, CustomerListEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SetCustomerPriceListCommand(company, customer, b.PriceList, b.Version), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> RemoveCustomerAsync(string company, string customer, int version, ISender sender, CancellationToken ct) =>
        (await sender.Send(new RemoveCustomerPriceListCommand(company, customer, version), ct)).ToNoContentResult();
}
