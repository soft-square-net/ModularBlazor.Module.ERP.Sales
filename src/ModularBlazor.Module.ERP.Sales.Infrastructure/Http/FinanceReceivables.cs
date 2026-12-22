using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using ModularBlazor.Module.ERP.Sales.UseCases;

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Http;

/// <summary>
/// <see cref="IReceivables"/> over Finance's API, through the gateway, as the caller: Finance decides who may see what a
/// customer owes. Asked only when a customer with a credit limit has an order approved.
/// </summary>
public sealed class FinanceReceivables(HttpClient http, IHttpContextAccessor accessor, ITenantContext tenant, IOptions<SalesOptions> options) : IReceivables
{
    private sealed record Balance(decimal Open);

    public async Task<decimal> OpenBalanceAsync(string company, string customer, CancellationToken ct)
    {
        if (!Uri.TryCreate(options.Value.ApiBaseUrl, UriKind.Absolute, out var gateway) || gateway.Scheme is not ("http" or "https"))
            throw new FinanceUnavailableException("Sales:ApiBaseUrl is not set to an http(s) address");

        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{gateway.ToString().TrimEnd('/')}/api/erp-finance/sales-orders/{Uri.EscapeDataString(company)}/customers/{Uri.EscapeDataString(customer)}/balance");
        var incoming = accessor.HttpContext?.Request.Headers;
        if (incoming?.Authorization.ToString() is { Length: > 0 } authorization)
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        var tenantId = incoming?[TenancyNames.Header].ToString() is { Length: > 0 } header ? header : tenant.TenantId;
        if (tenantId is not null) request.Headers.TryAddWithoutValidation(TenancyNames.Header, tenantId);

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
                throw new FinanceUnavailableException("Finance does not show you what the customer owes (you need to be allowed to read customer invoices).");
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<Balance>(new JsonSerializerOptions(JsonSerializerDefaults.Web), ct))?.Open
                   ?? throw new FinanceUnavailableException("Finance gave no balance.");
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or NotSupportedException
                                      || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new FinanceUnavailableException($"Finance could not be reached: {e.Message}", e);
        }
    }
}
