using EvoPdp.Application.Abstractions;
using EvoPdp.Domain.Audit;
using EvoPdp.Domain.Common;
using EvoPdp.Domain.Identity;
using EvoPdp.Domain.Org;
using EvoPdp.Shared;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Application.Org;

public sealed class OrgService(IAppDbContext db, IAuditTrail audit, TimeProvider clock, IValidator<SaveOrgUnitRequest> validator)
{
    public async Task<IReadOnlyList<OrgUnitDto>> GetTreeAsync(CancellationToken ct)
    {
        var units = await db.OrgUnits.AsNoTracking()
            .OrderBy(u => u.Path)
            .Select(u => new
            {
                u.Id,
                u.Code,
                u.Name,
                u.UnitType,
                u.ParentId,
                u.Path,
                u.HeadUserId,
                Processes = db.Processes.Count(p => p.OrgUnitId == u.Id),
            })
            .ToListAsync(ct);
        var heads = await HeadNamesAsync(units.Select(u => u.HeadUserId), ct);
        var dtos = units.Select(u => new OrgUnitDto(
            u.Id, u.Code, u.Name, u.UnitType, u.ParentId, u.Path.Count(c => c == '.'),
            u.HeadUserId is { } h ? heads.GetValueOrDefault(h) : null, u.Processes)).ToList();
        return DepthFirstByName(dtos);
    }

    /// <summary>Tree order for display: parents before children, siblings sorted by name.</summary>
    private static List<OrgUnitDto> DepthFirstByName(List<OrgUnitDto> units)
    {
        var ids = units.Select(u => u.Id).ToHashSet();
        var children = units.ToLookup(u => u.ParentId is { } p && ids.Contains(p) ? p : (Guid?)null);
        var result = new List<OrgUnitDto>(units.Count);
        var stack = new Stack<OrgUnitDto>(children[null].OrderByDescending(u => u.Name, StringComparer.CurrentCulture));
        while (stack.Count > 0)
        {
            var unit = stack.Pop();
            result.Add(unit);
            foreach (var child in children[unit.Id].OrderByDescending(u => u.Name, StringComparer.CurrentCulture))
            {
                stack.Push(child);
            }
        }

        return result;
    }

    public async Task<Result<Guid>> CreateAsync(SaveOrgUnitRequest request, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return Result<Guid>.Fail(validation.Errors[0].ErrorCode);
        }

        if (await db.OrgUnits.AnyAsync(u => u.Code == request.Code, ct))
        {
            return Result<Guid>.Fail(Errors.DuplicateCode);
        }

        OrgUnit? parent = null;
        if (request.ParentId is { } parentId && (parent = await db.OrgUnits.FirstOrDefaultAsync(u => u.Id == parentId, ct)) is null)
        {
            return Result<Guid>.Fail(Errors.InvalidParent);
        }

        var unit = new OrgUnit { Code = request.Code.Trim(), Name = request.Name.Trim(), UnitType = request.UnitType, HeadUserId = request.HeadUserId, Email = request.Email };
        unit.PlaceUnder(parent);
        db.OrgUnits.Add(unit);
        await db.SaveChangesAsync(ct);
        return Result<Guid>.Ok(unit.Id);
    }

    public async Task<Result> UpdateAsync(Guid id, SaveOrgUnitRequest request, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return Result.Fail(validation.Errors[0].ErrorCode);
        }

        var unit = await db.OrgUnits.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (unit is null)
        {
            return Result.Fail(Errors.NotFound);
        }

        if (await db.OrgUnits.AnyAsync(u => u.Code == request.Code && u.Id != id, ct))
        {
            return Result.Fail(Errors.DuplicateCode);
        }

        (unit.Code, unit.Name, unit.UnitType) = (request.Code.Trim(), request.Name.Trim(), request.UnitType);
        unit.HeadUserId = request.HeadUserId ?? unit.HeadUserId;
        unit.Email = request.Email ?? unit.Email;
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    /// <summary>Moves a unit under a new parent; descendants keep their relative position (AC-ORG-01).</summary>
    public async Task<Result> MoveAsync(Guid id, Guid? newParentId, CancellationToken ct)
    {
        var unit = await db.OrgUnits.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (unit is null)
        {
            return Result.Fail(Errors.NotFound);
        }

        OrgUnit? parent = null;
        if (newParentId is { } pid)
        {
            parent = await db.OrgUnits.FirstOrDefaultAsync(u => u.Id == pid, ct);
            var cycle = parent is not null && (parent.Path == unit.Path || parent.Path.StartsWith(unit.Path + ".", StringComparison.Ordinal));
            if (parent is null || cycle)
            {
                return Result.Fail(Errors.InvalidParent);
            }
        }

        var oldPath = unit.Path;
        unit.PlaceUnder(parent);
        audit.Record(Modules.Org, AuditActions.Move, nameof(OrgUnit), unit.Id.ToString(), unit.Code, new { from = oldPath, to = unit.Path });
        await db.SaveChangesAsync(ct);
        await db.RebaseOrgPathAsync(oldPath, unit.Path, ct);
        return Result.Ok();
    }

    public async Task<Result> ArchiveAsync(Guid id, Guid? userId, CancellationToken ct)
    {
        var unit = await db.OrgUnits.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (unit is null)
        {
            return Result.Fail(Errors.NotFound);
        }

        if (await db.OrgUnits.AnyAsync(u => u.ParentId == id, ct))
        {
            return Result.Fail("has_children");
        }

        unit.Archive(userId, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<IReadOnlyList<ProcessDto>> GetProcessesAsync(Guid? orgUnitId, CancellationToken ct)
    {
        var query = db.Processes.AsNoTracking();
        if (orgUnitId is { } uid)
        {
            query = query.Where(p => p.OrgUnitId == uid);
        }

        var rows = await query
            .OrderBy(p => p.Code)
            .Select(p => new { p.Id, p.Code, p.Name, p.ProcessType, p.OrgUnitId, Unit = db.OrgUnits.Where(u => u.Id == p.OrgUnitId).Select(u => u.Name).FirstOrDefault(), p.OwnerUserId })
            .ToListAsync(ct);
        var owners = await HeadNamesAsync(rows.Select(r => r.OwnerUserId), ct);
        return [.. rows.Select(r => new ProcessDto(r.Id, r.Code, r.Name, r.ProcessType, r.OrgUnitId, r.Unit ?? string.Empty,
            r.OwnerUserId is { } o ? owners.GetValueOrDefault(o) : null))];
    }

    public async Task<Result<Guid>> CreateProcessAsync(SaveProcessRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
        {
            return Result<Guid>.Fail("required");
        }

        if (!await db.OrgUnits.AnyAsync(u => u.Id == request.OrgUnitId, ct))
        {
            return Result<Guid>.Fail(Errors.InvalidParent);
        }

        if (await db.Processes.AnyAsync(p => p.Code == request.Code, ct))
        {
            return Result<Guid>.Fail(Errors.DuplicateCode);
        }

        var process = new Process
        {
            Code = request.Code.Trim(),
            Name = request.Name.Trim(),
            ProcessType = request.ProcessType,
            OrgUnitId = request.OrgUnitId,
            OwnerUserId = request.OwnerUserId,
            Description = request.Description,
        };
        db.Processes.Add(process);
        await db.SaveChangesAsync(ct);
        return Result<Guid>.Ok(process.Id);
    }

    private async Task<Dictionary<Guid, string>> HeadNamesAsync(IEnumerable<Guid?> ids, CancellationToken ct)
    {
        var wanted = ids.OfType<Guid>().Distinct().ToList();
        if (wanted.Count == 0)
        {
            return [];
        }

        return await db.UserSummaries.Where(u => wanted.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
    }
}

public sealed class SaveOrgUnitValidator : AbstractValidator<SaveOrgUnitRequest>
{
    public SaveOrgUnitValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(30).Matches("^[A-Za-z0-9_.-]+$").WithErrorCode("invalid_code_format");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200).WithErrorCode("required");
        RuleFor(x => x.UnitType).Must(t => UnitTypes.All.Contains(t)).WithErrorCode("invalid_unit_type");
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrEmpty(x.Email)).WithErrorCode("invalid_email");
    }
}
