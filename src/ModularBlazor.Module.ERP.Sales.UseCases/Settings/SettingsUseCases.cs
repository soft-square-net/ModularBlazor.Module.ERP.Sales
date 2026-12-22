using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Settings;

public sealed record ApprovalLimitDto(string UserId, decimal? Limit, int Version)
{
    public static ApprovalLimitDto From(ApprovalLimit l) => new(l.UserId, l.Limit, l.Version);
}

/// <param name="Version">0 until the company's settings are first saved.</param>
public sealed record SettingsDto(string CompanyCode, decimal? DefaultApprovalLimit, int Version, IReadOnlyList<ApprovalLimitDto> Limits);

internal static class SettingsReader
{
    public static async Task<SettingsDto> ReadAsync(IReadRepository<SalesSettings> settings, IReadRepository<ApprovalLimit> limits, string company, CancellationToken ct)
    {
        var saved = await settings.FirstOrDefaultAsync(new SalesSettingsSpec(company), ct);
        var rows = (await limits.ListAsync(new ApprovalLimitsSpec(company), ct)).Select(ApprovalLimitDto.From).ToList();
        return new(company, saved?.DefaultApprovalLimit, saved?.Version ?? 0, rows);
    }
}

public sealed record GetSettingsQuery(string Company) : IQuery<Result<SettingsDto>>;

public sealed class GetSettingsHandler(IReadRepository<SalesSettings> settings, IReadRepository<ApprovalLimit> limits, CompanyDirectory companies)
    : IQueryHandler<GetSettingsQuery, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(GetSettingsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        return await SettingsReader.ReadAsync(settings, limits, company.Value.Code, ct);
    }
}

public sealed record UpdateSettingsCommand(string Company, int Version, decimal? DefaultApprovalLimit) : ICommand<Result<SettingsDto>>;

public sealed class UpdateSettingsHandler(
    IRepository<SalesSettings> settings, IReadRepository<SalesSettings> settingReads, IReadRepository<ApprovalLimit> limits, CompanyDirectory companies,
    IIntegrationEvents events)
    : ICommandHandler<UpdateSettingsCommand, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(UpdateSettingsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();

        var saved = await settings.FirstOrDefaultAsync(new SalesSettingsSpec(company.Value.Code), ct);
        if (saved is null)
        {
            if (command.Version != 0) return Result<SettingsDto>.Conflict(Stale.Message("The sales settings"));
            saved = SalesSettings.Create(company.Value.Code, command.DefaultApprovalLimit);
            Publish(events, saved);
            await settings.AddAsync(saved, ct);
        }
        else
        {
            if (saved.Version != command.Version) return Result<SettingsDto>.Conflict(Stale.Message("The sales settings"));
            saved.Update(command.DefaultApprovalLimit);
            Publish(events, saved);
            await settings.UpdateAsync(saved, ct);
        }
        return await SettingsReader.ReadAsync(settingReads, limits, saved.CompanyCode, ct);
    }

    private static void Publish(IIntegrationEvents events, SalesSettings s) => events.Publish(
        SalesEvents.SettingsChanged, new SettingsChanged(s.CompanyCode, s.DefaultApprovalLimit, s.Version), $"settings:{s.CompanyCode}");
}

/// <summary>Sets what one user may approve. Version 0 adds the user's row; a null limit means any order.</summary>
public sealed record SetApprovalLimitCommand(string Company, string UserId, int Version, decimal? Limit) : ICommand<Result<SettingsDto>>;

public sealed class SetApprovalLimitHandler(
    IRepository<ApprovalLimit> limits, IReadRepository<ApprovalLimit> limitReads, IReadRepository<SalesSettings> settings, CompanyDirectory companies)
    : ICommandHandler<SetApprovalLimitCommand, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(SetApprovalLimitCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        var user = command.UserId.Trim();

        var saved = await limits.FirstOrDefaultAsync(new ApprovalLimitOfUserSpec(company.Value.Code, user), ct);
        if (saved is null)
        {
            if (command.Version != 0) return Result<SettingsDto>.Conflict(Stale.Message("The approval limit"));
            await limits.AddAsync(ApprovalLimit.Create(company.Value.Code, user, command.Limit), ct);
        }
        else
        {
            if (saved.Version != command.Version) return Result<SettingsDto>.Conflict(Stale.Message("The approval limit"));
            saved.Update(command.Limit);
            await limits.UpdateAsync(saved, ct);
        }
        return await SettingsReader.ReadAsync(settings, limitReads, company.Value.Code, ct);
    }
}

public sealed record RemoveApprovalLimitCommand(string Company, string UserId, int Version) : ICommand<Result<SettingsDto>>;

public sealed class RemoveApprovalLimitHandler(
    IRepository<ApprovalLimit> limits, IReadRepository<ApprovalLimit> limitReads, IReadRepository<SalesSettings> settings, CompanyDirectory companies)
    : ICommandHandler<RemoveApprovalLimitCommand, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(RemoveApprovalLimitCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        if (await limits.FirstOrDefaultAsync(new ApprovalLimitOfUserSpec(company.Value.Code, command.UserId.Trim()), ct) is not { } saved)
            return Result<SettingsDto>.NotFound("That user has no approval limit of their own.");
        if (saved.Version != command.Version) return Result<SettingsDto>.Conflict(Stale.Message("The approval limit"));
        await limits.DeleteAsync(saved, ct);
        return await SettingsReader.ReadAsync(settings, limitReads, company.Value.Code, ct);
    }
}
