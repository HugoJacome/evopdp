using EvoPdp.Domain.Identity;

namespace EvoPdp.Domain.Tests;

public sealed class PermissionMatrixTests
{
    private static RolePermission? Grant(string role, string module)
    {
        var seed = PermissionMatrix.Roles.Single(r => r.Name == role);
        return seed.Grants.TryGetValue(module, out var letters) ? PermissionMatrix.ToPermission(Guid.Empty, module, letters) : null;
    }

    [Fact]
    public void Six_predefined_roles_and_2fa_is_mandatory_for_admin_dpo_ciso_and_auditor()
    {
        Assert.Equal(6, PermissionMatrix.Roles.Count);
        var mandatory = PermissionMatrix.Roles.Where(r => r.RequiresTwoFactor).Select(r => r.Name).Order().ToList();
        Assert.Equal(new[] { SystemRoles.Admin, SystemRoles.Auditor, SystemRoles.Dpo, SystemRoles.Ciso }.Order(), mandatory);
    }

    [Fact]
    public void Administrator_configures_but_does_not_approve_compliance_content()
    {
        Assert.True(Grant(SystemRoles.Admin, Modules.Users)!.CanEdit);
        Assert.False(Grant(SystemRoles.Admin, Modules.Ropa)!.CanApprove);
        Assert.False(Grant(SystemRoles.Admin, Modules.Ropa)!.CanEdit);
        Assert.Null(Grant(SystemRoles.Admin, Modules.Rights));
    }

    [Fact]
    public void Dpo_approves_ropa_and_ciso_approves_treatment_plans()
    {
        Assert.True(Grant(SystemRoles.Dpo, Modules.Ropa)!.Allows(PermissionAction.Approve));
        Assert.True(Grant(SystemRoles.Ciso, Modules.Plans)!.Allows(PermissionAction.Approve));
        Assert.False(Grant(SystemRoles.Dpo, Modules.Plans)!.Allows(PermissionAction.Approve));
    }

    [Fact]
    public void Process_owner_is_limited_to_own_units_and_auditor_is_read_only_outside_audits()
    {
        Assert.True(Grant(SystemRoles.ProcessOwner, Modules.Ropa)!.UnitsOnly);
        Assert.Null(Grant(SystemRoles.ProcessOwner, Modules.AuditTrail));
        var auditor = PermissionMatrix.Roles.Single(r => r.Name == SystemRoles.Auditor);
        var editable = auditor.Grants.Where(g => g.Value.Contains('E')).Select(g => g.Key);
        Assert.Equal([Modules.Assurance], editable);
    }

    [Fact]
    public void Viewer_only_sees_dashboard_reports_and_documents()
    {
        var viewer = PermissionMatrix.Roles.Single(r => r.Name == SystemRoles.Viewer);
        Assert.Equal(new[] { Modules.Dashboard, Modules.Files, Modules.Reporting }, viewer.Grants.Keys.Order());
    }
}
