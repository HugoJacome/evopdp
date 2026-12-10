using EvoPdp.Application.Abstractions;
using EvoPdp.Domain.Common;
using EvoPdp.Domain.Identity;
using EvoPdp.Infrastructure.Persistence;
using EvoPdp.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace EvoPdp.Infrastructure.Identity;

public sealed record CreateUserCommand(string Email, string FullName, string? Position, Guid? OrgUnitId, string Password, IReadOnlyList<string> Roles, IReadOnlyList<Guid>? UnitScope = null);

public sealed record RoleDto(Guid Id, string Name, bool IsSystem, bool RequiresTwoFactor, IReadOnlyList<ModulePermissionDto> Permissions);

public sealed class UserAdminService(AppDbContext db, UserManager<AppUser> users, ITenantContext tenant, IAuditTrail audit, IMemoryCache cache, PermissionService perms, TimeProvider clock)
{
    public async Task<MeDto> GetMeAsync(Guid userId, bool sessionHasMfa, CancellationToken ct)
    {
        var me = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.Email, u.TwoFactorEnabled, Tenant = db.Tenants.Select(t => t.LegalName).FirstOrDefault() })
            .SingleAsync(ct);
        var roles = await db.UserRoles.AsNoTracking().Where(r => r.UserId == userId).Select(r => r.Role!.Name).ToListAsync(ct);
        var permissions = await perms.GetAsync(userId, ct);
        var requires = await perms.RequiresTwoFactorAsync(userId, ct);
        return new MeDto(userId, me.FullName, me.Email ?? string.Empty, me.Tenant ?? string.Empty, roles,
            me.TwoFactorEnabled, requires && !sessionHasMfa, [.. permissions.Values]);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking().Include(r => r.Permissions).OrderBy(r => r.Name).ToListAsync(ct);
        return [.. roles.Select(r => new RoleDto(r.Id, r.Name, r.IsSystem, r.RequiresTwoFactor,
            [.. r.Permissions.OrderBy(p => p.Module).Select(p => new ModulePermissionDto(p.Module, p.CanView, p.CanEdit, p.CanApprove, p.CanExport, p.UnitsOnly))]))];
    }

    public async Task<PagedResult<UserListItemDto>> ListAsync(PageRequest page, CancellationToken ct)
    {
        var q = db.Users.AsNoTracking();
        var total = await q.LongCountAsync(ct);
        var rows = await q.OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Skip(page.Skip).Take(page.SafeSize)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.Position,
                u.TwoFactorEnabled,
                u.Status,
                u.LastLoginAtUtc,
                Roles = db.UserRoles.Where(r => r.UserId == u.Id).Select(r => r.Role!.Name).ToList(),
            })
            .ToListAsync(ct);
        var items = rows.Select(u => new UserListItemDto(u.Id, u.FullName, u.Email ?? string.Empty, u.Position, u.Roles, u.TwoFactorEnabled, u.Status, u.LastLoginAtUtc)).ToList();
        return new PagedResult<UserListItemDto>(items, page.SafePage, page.SafeSize, total);
    }

    public async Task<Result<Guid>> CreateAsync(CreateUserCommand cmd, CancellationToken ct)
    {
        var roles = await db.Roles.Where(r => cmd.Roles.Contains(r.Name)).ToListAsync(ct);
        if (roles.Count != cmd.Roles.Distinct().Count())
        {
            return Result<Guid>.Fail("unknown_role");
        }

        var user = new AppUser
        {
            TenantId = tenant.RequireTenant(),
            Email = cmd.Email.Trim(),
            UserName = cmd.Email.Trim(),
            FullName = cmd.FullName.Trim(),
            Position = cmd.Position,
            OrgUnitId = cmd.OrgUnitId,
            EmailConfirmed = true,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
        };
        var created = await users.CreateAsync(user, cmd.Password);
        if (!created.Succeeded)
        {
            return Result<Guid>.Fail(MapIdentityError(created.Errors.Select(e => e.Code).FirstOrDefault()));
        }

        foreach (var role in roles)
        {
            var scoped = cmd.UnitScope is { Count: > 0 } && role.Name == SystemRoles.ProcessOwner;
            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id, ScopeAll = !scoped });
            if (scoped)
            {
                db.UserRoleUnits.AddRange(cmd.UnitScope!.Select(u => new UserRoleUnit { UserId = user.Id, RoleId = role.Id, OrgUnitId = u }));
            }
        }

        audit.Record(Modules.Users, "roles_assigned", nameof(AppUser), user.Id.ToString(), data: new { roles = roles.Select(r => r.Name) });
        await db.SaveChangesAsync(ct);
        cache.Remove(PermissionService.CacheKey(user.Id));
        return Result<Guid>.Ok(user.Id);
    }

    private static string MapIdentityError(string? code)
    {
        if (code is "DuplicateEmail" or "DuplicateUserName")
        {
            return "duplicate_email";
        }

        if (code is null)
        {
            return "invalid_user";
        }

        return code.StartsWith("Password", StringComparison.Ordinal) || code == Errors.WeakPassword ? Errors.WeakPassword : code;
    }
}
