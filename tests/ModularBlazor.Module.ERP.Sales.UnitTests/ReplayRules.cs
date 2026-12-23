using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using ModularBlazor.Module.ERP.Sales.UseCases;
using ModularBlazor.Module.ERP.Sales.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Sales.UnitTests;

public sealed class ReplayRules
{
    [Fact]
    public void ReplayHasItsOwnPermissionThatAnImpersonatorDoesNotGet()
    {
        var replay = SalesPermissions.All.Single(p => p.Name == "erp-sales.replay");
        replay.BlockedWhileActing.ShouldBeTrue();
        SalesPermissions.Replay.ShouldBe("erp-sales.replay");
    }

    [Fact]
    public void TheReplayEndpointAsksForThatPermissionOnly()
    {
        var app = WebApplication.CreateBuilder().Build();
        ReplayEndpoints.Map(app.MapGroup("/replay"));

        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>().Single();

        endpoint.RoutePattern.RawText.ShouldBe("/replay/{company}");
        endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.ShouldBe(["POST"]);
        var policy = endpoint.Metadata.GetMetadata<AuthorizationPolicy>().ShouldNotBeNull();
        policy.Requirements.OfType<PermissionRequirement>().Single().AnyOf.ShouldBe([SalesPermissions.Replay]);
    }
}
