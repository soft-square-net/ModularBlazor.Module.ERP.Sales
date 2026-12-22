using ModularBlazor.Module.ERP.Sales.UseCases.Parties;
using ModularBlazor.Module.ERP.Sales.UseCases.Settings;

namespace ModularBlazor.Module.ERP.Sales.Web.Endpoints;

/// <summary>A company's sales settings and the approval limit of each user.</summary>
public static class SettingsEndpoints
{
    public sealed record SettingsEdit(int Version, decimal? DefaultApprovalLimit);

    public sealed record LimitEdit(int Version, decimal? Limit);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", GetAsync).RequirePermission(SalesPermissions.SettingsRead).WithName("Sales_GetSettings");
        group.MapPut("/{company}", UpdateAsync).RequirePermission(SalesPermissions.SettingsWrite).WithName("Sales_UpdateSettings");
        group.MapPut("/{company}/limits/{user}", SetLimitAsync).RequirePermission(SalesPermissions.SettingsWrite).WithName("Sales_SetApprovalLimit");
        group.MapDelete("/{company}/limits/{user}", RemoveLimitAsync).RequirePermission(SalesPermissions.SettingsWrite).WithName("Sales_RemoveApprovalLimit");
    }

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> GetAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetSettingsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> UpdateAsync(string company, SettingsEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateSettingsCommand(company, b.Version, b.DefaultApprovalLimit), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> SetLimitAsync(string company, string user, LimitEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SetApprovalLimitCommand(company, user, b.Version, b.Limit), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> RemoveLimitAsync(
        string company, string user, int version, ISender sender, CancellationToken ct) =>
        (await sender.Send(new RemoveApprovalLimitCommand(company, user, version), ct)).ToOkResult();
}

public static class CustomerEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapGet("/", ListAsync).RequirePermission(SalesPermissions.OrdersRead).WithName("Sales_ListCustomers");

    private static async Task<Results<Ok<CustomerPage>, ProblemHttpResult>> ListAsync(
        ISender sender, CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) =>
        (await sender.Send(new ListCustomersQuery(search, page, pageSize), ct)).ToOkResult();
}
