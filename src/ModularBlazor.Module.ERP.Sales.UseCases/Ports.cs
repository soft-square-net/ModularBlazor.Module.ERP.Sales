namespace ModularBlazor.Module.ERP.Sales.UseCases;

public sealed record CompanyInfo(string Code, string NameEn, string NameAr, string BaseCurrency, bool IsActive, int Version);

public interface ICompanyLookup
{
    /// <summary>Null: MasterData has no such company, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CompanyInfo?> FindAsync(string code, CancellationToken ct);
}

public sealed record PartyInfo(string Code, string NameEn, string NameAr, bool IsCustomer, bool IsActive, int Version, decimal? CreditLimit = null);

public interface IPartyLookup
{
    /// <summary>Null: MasterData has no such party, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<PartyInfo?> FindAsync(string code, CancellationToken ct);
}

public sealed class MasterDataUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>What a customer still owes, from Finance (read as the caller: Finance decides who may see it).</summary>
public interface IReceivables
{
    /// <summary>The open amount of the customer's posted invoices, after credit notes and receipts.</summary>
    /// <exception cref="FinanceUnavailableException">Finance could not be asked, or the caller may not see it.</exception>
    Task<decimal> OpenBalanceAsync(string company, string customer, CancellationToken ct);
}

public sealed class FinanceUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The items MasterData has, read as the caller, to bring in the ones this module has not heard of.</summary>
public interface IItemSource
{
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<IReadOnlyList<Items.ItemChanged>> ListAllAsync(CancellationToken ct);
}

/// <summary>A database transaction around several reads and writes.</summary>
public interface ITransactions
{
    /// <summary>Commits when the result is a success; anything else, and any exception, rolls everything back.</summary>
    Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) where T : Ardalis.Result.IResult;
}

/// <summary>Gives sales orders and quotations their numbers, per company, kind and year, without gaps.</summary>
public interface ISalesNumbers
{
    /// <summary>Makes sure the counter exists. Call it before the transaction: a counter made in a race is simply found.</summary>
    Task EnsureAsync(string companyCode, string documentType, int year, CancellationToken ct);

    /// <summary>
    /// The next number, such as "SO-2027-000001". Call it inside the transaction that saves the order: the counter stays
    /// locked until that commits, and a rollback gives the number back.
    /// </summary>
    Task<string> NextAsync(string companyCode, string documentType, DateOnly date, CancellationToken ct);
}

internal static class Stale
{
    public static string Message(string what) => $"{what} was changed by someone else; reload it and try again.";
}
