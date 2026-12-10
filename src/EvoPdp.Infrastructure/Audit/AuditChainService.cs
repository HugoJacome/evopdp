using EvoPdp.Infrastructure.Persistence;
using EvoPdp.Shared;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Infrastructure.Audit;

/// <summary>Runs the database verifier of the audit hash chain for the current tenant (AC-AT-02).</summary>
public sealed class AuditChainService(AppDbContext db)
{
    public async Task<AuditChainStatusDto> VerifyAsync(CancellationToken ct)
    {
        var row = await db.Database
            .SqlQueryRaw<ChainRow>("SELECT checked, first_broken_id FROM audit_verify_chain()")
            .SingleAsync(ct);
        return new AuditChainStatusDto(row.FirstBrokenId is null, row.FirstBrokenId, row.Checked);
    }

    private sealed record ChainRow(long Checked, long? FirstBrokenId);
}
