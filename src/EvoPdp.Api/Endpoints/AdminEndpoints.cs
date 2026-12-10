using EvoPdp.Api.Infrastructure;
using EvoPdp.Application.Audit;
using EvoPdp.Domain.Identity;
using EvoPdp.Infrastructure.Audit;
using EvoPdp.Infrastructure.Identity;
using EvoPdp.Shared;

namespace EvoPdp.Api.Endpoints;

public sealed record CreateUserRequest(string Email, string FullName, string? Position, Guid? OrgUnitId, string Password, IReadOnlyList<string> Roles, IReadOnlyList<Guid>? UnitScope);

public static class AdminEndpoints
{
    public static RouteGroupBuilder MapAdmin(this RouteGroupBuilder api)
    {
        var audit = api.MapGroup("/audit").WithTags("Bitácora").RequireAuthorization();
        audit.MapGet("/", async ([AsParameters] AuditQuery q, AuditQueries svc, CancellationToken ct) =>
                TypedResults.Ok(await svc.SearchAsync(new AuditFilter(q.Module, q.Action, q.UserId, q.From, q.To), new PageRequest(q.Page ?? 1, q.Size ?? 25), ct)))
            .RequirePermission(Modules.AuditTrail, PermissionAction.View);
        audit.MapGet("/verify", async (AuditChainService svc, CancellationToken ct) => TypedResults.Ok(await svc.VerifyAsync(ct))).RequirePermission(Modules.AuditTrail, PermissionAction.View);

        var users = api.MapGroup("/users").WithTags("Usuarios").RequireAuthorization();
        users.MapGet("/", async (int? page, int? size, UserAdminService svc, CancellationToken ct) =>
                TypedResults.Ok(await svc.ListAsync(new PageRequest(page ?? 1, size ?? 25), ct)))
            .RequirePermission(Modules.Users, PermissionAction.View);
        users.MapPost("/", CreateUserAsync).RequirePermission(Modules.Users, PermissionAction.Edit);
        users.MapGet("/roles", async (UserAdminService svc, CancellationToken ct) => TypedResults.Ok(await svc.GetRolesAsync(ct))).RequirePermission(Modules.Users, PermissionAction.View);
        return audit;
    }

    private static async Task<IResult> CreateUserAsync(CreateUserRequest r, UserAdminService svc, CancellationToken ct)
    {
        var result = await svc.CreateAsync(new CreateUserCommand(r.Email, r.FullName, r.Position, r.OrgUnitId, r.Password, r.Roles, r.UnitScope), ct);
        if (result.IsSuccess)
        {
            return TypedResults.Created($"/api/users/{result.Value}", new { id = result.Value });
        }

        return Problems.Result(result.Error, result.Error == "duplicate_email" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest);
    }

    public sealed record AuditQuery(string? Module, string? Action, Guid? UserId, DateTime? From, DateTime? To, int? Page, int? Size);
}
