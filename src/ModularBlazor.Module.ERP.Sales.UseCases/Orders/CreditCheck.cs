using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Orders;

/// <summary>
/// The credit limit of a customer (MasterData's, kept on the copy), checked when an order is approved. What the customer would
/// owe is what Finance shows open on their posted invoices, plus what their other approved and closed orders may still add (not
/// yet invoiced), plus this order's own not yet invoiced value. Over the limit, the order is not approved: raise the limit in
/// MasterData, or have the customer pay. A customer without a limit is not checked, and Finance is not asked.
/// </summary>
public sealed class CreditCheck(IReadRepository<PartyCopy> parties, IReadRepository<SalesOrder> orders, IReceivables receivables)
{
    /// <returns>Success, or why the order cannot be approved: a refusal (Conflict) or Finance not answering (Unavailable).</returns>
    public async Task<Result> CheckAsync(SalesOrder order, CancellationToken ct)
    {
        var customer = await parties.FirstOrDefaultAsync(new PartyCopyByCodeSpec(order.CustomerCode), ct);
        if (customer?.CreditLimit is not { } limit) return Result.Success();

        decimal open;
        try
        {
            open = await receivables.OpenBalanceAsync(order.CompanyCode, order.CustomerCode, ct);
        }
        catch (FinanceUnavailableException e)
        {
            return Result.Unavailable($"The credit limit of {order.CustomerCode} cannot be checked: {e.Message}");
        }

        var others = (await orders.ListAsync(new CommittedOrdersSpec(order.CompanyCode, order.CustomerCode, order.Id), ct)).Sum(o => o.Uninvoiced);
        var own = order.ToCommit;
        var owed = open + others + own;
        return owed > limit
            ? Result.Conflict($"{order.Number}: {order.CustomerCode} would owe {owed:0.##} ({open:0.##} unpaid on invoices, {others:0.##} on other approved orders, {own:0.##} on this one), " +
                              $"above the credit limit of {limit:0.##}. Raise the limit in MasterData, or approve it after the customer pays.")
            : Result.Success();
    }
}
