using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.Sales.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class SalesTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected SalesTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل" } ]
            """,
        ["/api/erp-sales/customers"] = """
            { "page": 1, "pageSize": 100, "total": 1, "items": [ { "code": "CUS1", "nameEn": "Paper Co", "nameAr": "شركة الورق", "isActive": true } ] }
            """,
        ["/api/erp-sales/items"] = """
            { "page": 1, "pageSize": 100, "total": 1, "items": [
              { "code": "PEN", "nameEn": "Pen", "nameAr": "قلم", "unitCode": "PCS", "isStockable": true, "tracking": "None", "isActive": true } ] }
            """,
        ["/api/erp-sales/orders/HQ"] = """
            { "total": 2, "items": [
              { "id": 5, "number": null, "revision": 0, "status": "Draft", "customerCode": "CUS1", "orderDate": "2027-03-01", "total": 50, "currency": "EGP" },
              { "id": 6, "number": "SO-2027-000001", "revision": 0, "status": "Submitted", "customerCode": "CUS1", "orderDate": "2027-03-02", "total": 120.5, "currency": "EGP" } ] }
            """,
        ["/api/erp-sales/orders/HQ/5"] = """
            { "id": 5, "companyCode": "HQ", "revision": 0, "status": "Draft", "customerCode": "CUS1", "currency": "EGP", "orderDate": "2027-03-01", "total": 50,
              "createdBy": "mona", "version": 0, "lines": [ { "lineNumber": 1, "itemCode": "PEN", "quantity": 10, "unitPrice": 5, "listPrice": 5, "total": 50 } ] }
            """,
        ["/api/erp-sales/orders/HQ/6"] = """
            { "id": 6, "companyCode": "HQ", "number": "SO-2027-000001", "revision": 0, "status": "Submitted", "customerCode": "CUS1", "currency": "EGP", "orderDate": "2027-03-02",
              "total": 120.5, "createdBy": "mona", "version": 1, "lines": [ { "lineNumber": 1, "itemCode": "PEN", "quantity": 10, "unitPrice": 12.05, "listPrice": 5, "total": 120.5 } ] }
            """,
        ["/api/erp-sales/orders/HQ/6/approve"] = """
            { "id": 6, "companyCode": "HQ", "number": "SO-2027-000001", "revision": 0, "status": "Approved", "customerCode": "CUS1", "currency": "EGP", "orderDate": "2027-03-02",
              "total": 120.5, "createdBy": "mona", "approvedBy": "sara", "version": 2, "lines": [ { "lineNumber": 1, "itemCode": "PEN", "quantity": 10, "unitPrice": 12.05, "listPrice": 5, "total": 120.5 } ] }
            """,
        ["/api/erp-sales/settings/HQ"] = """
            { "companyCode": "HQ", "defaultApprovalLimit": 1000, "version": 2,
              "limits": [ { "userId": "sara", "limit": 500, "version": 0 } ] }
            """,
        ["/api/erp-sales/price-lists/HQ"] = """
            [ { "code": "RETAIL", "nameEn": "Retail", "nameAr": "تجزئة", "currency": "EGP", "isActive": true, "isDefault": true, "lineCount": 2, "version": 1 } ]
            """,
        ["/api/erp-sales/price-lists/HQ/RETAIL"] = """
            { "companyCode": "HQ", "code": "RETAIL", "nameEn": "Retail", "nameAr": "تجزئة", "currency": "EGP", "isActive": true, "isDefault": true, "version": 1,
              "lines": [ { "itemCode": "PEN", "price": 5, "minQuantity": 0 }, { "itemCode": "PEN", "price": 4, "minQuantity": 100, "validFrom": "2027-01-01" } ] }
            """,
        ["/api/erp-sales/price-lists/HQ/customers"] = """
            [ { "customerCode": "CUS1", "priceListCode": "RETAIL", "version": 0 } ]
            """,
        ["/api/erp-sales/quotations/HQ"] = """
            { "total": 2, "items": [
              { "id": 7, "number": null, "status": "Draft", "customerCode": "CUS1", "quotationDate": "2027-03-01", "validUntil": "2027-03-31", "total": 50, "currency": "EGP", "isExpired": false },
              { "id": 8, "number": "QT-2027-000001", "status": "Sent", "customerCode": "CUS1", "quotationDate": "2027-03-02", "validUntil": "2027-03-31", "total": 120.5, "currency": "EGP", "isExpired": false } ] }
            """,
        ["/api/erp-sales/quotations/HQ/7"] = """
            { "id": 7, "companyCode": "HQ", "status": "Draft", "customerCode": "CUS1", "currency": "EGP", "quotationDate": "2027-03-01", "validUntil": "2027-03-31", "total": 50,
              "createdBy": "mona", "isExpired": false, "version": 0, "lines": [ { "lineNumber": 1, "itemCode": "PEN", "quantity": 10, "unitPrice": 5, "listPrice": 5, "total": 50 } ] }
            """,
        ["/api/erp-sales/quotations/HQ/8"] = """
            { "id": 8, "companyCode": "HQ", "number": "QT-2027-000001", "status": "Sent", "customerCode": "CUS1", "currency": "EGP", "quotationDate": "2027-03-02", "validUntil": "2027-03-31",
              "total": 120.5, "createdBy": "mona", "isExpired": false, "version": 1, "lines": [ { "lineNumber": 1, "itemCode": "PEN", "quantity": 10, "unitPrice": 12.05, "listPrice": 12.05, "total": 120.5 } ] }
            """,
        ["/api/erp-sales/quotations/HQ/8/accept"] = """
            { "id": 8, "companyCode": "HQ", "number": "QT-2027-000001", "status": "Accepted", "customerCode": "CUS1", "currency": "EGP", "quotationDate": "2027-03-02", "validUntil": "2027-03-31",
              "total": 120.5, "createdBy": "mona", "isExpired": false, "version": 2, "lines": [ { "lineNumber": 1, "itemCode": "PEN", "quantity": 10, "unitPrice": 12.05, "listPrice": 12.05, "total": 120.5 } ] }
            """,
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        return Task.FromResult(Answers.TryGetValue(path, out var json)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
