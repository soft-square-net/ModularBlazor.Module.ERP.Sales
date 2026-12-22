using Microsoft.EntityFrameworkCore;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases;

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data;

public sealed class Transactions(SalesDbContext db) : ITransactions
{
    public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) where T : Ardalis.Result.IResult =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear(); // a retry reads everything again
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var result = await work(token);
            if (result.Status is Ardalis.Result.ResultStatus.Ok) await transaction.CommitAsync(token);
            return result;
        }, ct);
}

/// <summary>
/// The increment is one UPDATE, which locks the counter's row until the caller's transaction ends, on every engine.
/// A second caller waits there, so two orders never get one number.
/// </summary>
public sealed class SalesNumbers(SalesDbContext db) : ISalesNumbers
{
    public async Task EnsureAsync(string companyCode, string documentType, int year, CancellationToken ct)
    {
        _ = SalesDocumentTypes.Prefix(documentType); // refuses a type this module does not number
        if (await Counter(companyCode, documentType, year).AnyAsync(ct)) return;
        try
        {
            db.Add(new SalesCounter(companyCode, documentType, year));
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (!await Counter(companyCode, documentType, year).AnyAsync(ct)) throw; // anything but a lost race
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public async Task<string> NextAsync(string companyCode, string documentType, DateOnly date, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A number is taken inside the transaction that saves its order.");

        var counter = Counter(companyCode, documentType, date.Year);
        if (await counter.ExecuteUpdateAsync(s => s.SetProperty(c => c.LastNumber, c => c.LastNumber + 1), ct) == 0)
            throw new InvalidOperationException($"The counter of {documentType} {date.Year} was not made before the transaction.");
        var last = await counter.Select(c => c.LastNumber).SingleAsync(ct);
        return SalesCounter.Format(SalesDocumentTypes.Prefix(documentType), date.Year, last);
    }

    private IQueryable<SalesCounter> Counter(string companyCode, string documentType, int year) =>
        db.SalesCounters.Where(c => c.CompanyCode == companyCode && c.DocumentType == documentType && c.Year == year);
}
