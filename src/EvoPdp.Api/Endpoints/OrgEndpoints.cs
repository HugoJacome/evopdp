using System.Security.Claims;
using EvoPdp.Api.Infrastructure;
using EvoPdp.Application.Catalogs;
using EvoPdp.Application.Org;
using EvoPdp.Domain.Identity;
using EvoPdp.Shared;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EvoPdp.Api.Endpoints;

public static class OrgEndpoints
{
    public static RouteGroupBuilder MapOrg(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/org").WithTags("Estructura").RequireAuthorization();
        g.MapGet("/units", async (OrgService svc, CancellationToken ct) => TypedResults.Ok(await svc.GetTreeAsync(ct)))
            .RequirePermission(Modules.Org, PermissionAction.View);
        g.MapPost("/units", CreateAsync).RequirePermission(Modules.Org, PermissionAction.Edit);
        g.MapPut("/units/{id:guid}", UpdateAsync).RequirePermission(Modules.Org, PermissionAction.Edit);
        g.MapPost("/units/{id:guid}/move", MoveAsync).RequirePermission(Modules.Org, PermissionAction.Edit);
        g.MapDelete("/units/{id:guid}", ArchiveAsync).RequirePermission(Modules.Org, PermissionAction.Edit);
        g.MapGet("/processes", async (Guid? orgUnitId, OrgService svc, CancellationToken ct) => TypedResults.Ok(await svc.GetProcessesAsync(orgUnitId, ct)))
            .RequirePermission(Modules.Org, PermissionAction.View);
        g.MapPost("/processes", CreateProcessAsync).RequirePermission(Modules.Org, PermissionAction.Edit);

        api.MapGet("/catalogs", async (string? catalog, CatalogQueries q, CancellationToken ct) => TypedResults.Ok(await q.ListAsync(catalog, ct)))
            .WithTags("Catálogos").RequireAuthorization().RequirePermission(Modules.Dashboard, PermissionAction.View);
        return g;
    }

    private static async Task<IResult> CreateAsync(SaveOrgUnitRequest request, OrgService svc, CancellationToken ct)
    {
        var r = await svc.CreateAsync(request, ct);
        return r.IsSuccess ? TypedResults.Created($"/api/org/units/{r.Value}", new { id = r.Value }) : ToProblem(r.Error);
    }

    private static async Task<IResult> UpdateAsync(Guid id, SaveOrgUnitRequest request, OrgService svc, CancellationToken ct) =>
        ToResult(await svc.UpdateAsync(id, request, ct));

    private static async Task<IResult> MoveAsync(Guid id, MoveOrgUnitRequest request, OrgService svc, CancellationToken ct) =>
        ToResult(await svc.MoveAsync(id, request.NewParentId, ct));

    private static async Task<IResult> ArchiveAsync(Guid id, ClaimsPrincipal user, OrgService svc, CancellationToken ct) =>
        ToResult(await svc.ArchiveAsync(id, user.UserId(), ct));

    private static async Task<IResult> CreateProcessAsync(SaveProcessRequest request, OrgService svc, CancellationToken ct)
    {
        var r = await svc.CreateProcessAsync(request, ct);
        return r.IsSuccess ? TypedResults.Created($"/api/org/processes/{r.Value}", new { id = r.Value }) : ToProblem(r.Error);
    }

    private static IResult ToResult(Domain.Common.Result r) => r.IsSuccess ? TypedResults.NoContent() : ToProblem(r.Error);

    private static IResult ToProblem(string? error) => error switch
    {
        "not_found" => TypedResults.NotFound(),
        "duplicate_code" or "has_children" => Problems.Result(error, StatusCodes.Status409Conflict),
        _ => Problems.Result(error),
    };
}
