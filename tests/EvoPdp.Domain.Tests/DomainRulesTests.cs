using EvoPdp.Domain.Catalogs;
using EvoPdp.Domain.Identity;
using EvoPdp.Domain.Org;
using EvoPdp.Shared;

namespace EvoPdp.Domain.Tests;

public sealed class DomainRulesTests
{
    [Fact]
    public void Org_unit_path_is_built_from_ancestors()
    {
        var root = new OrgUnit { Code = "PRE", Name = "Prefectura" };
        root.PlaceUnder(null);
        var child = new OrgUnit { Code = "DTH", Name = "Talento Humano" };
        child.PlaceUnder(root);

        Assert.Equal(OrgUnit.Label(root.Id), root.Path);
        Assert.Equal($"{root.Path}.{OrgUnit.Label(child.Id)}", child.Path);
        Assert.Equal(root.Id, child.ParentId);
        Assert.Matches("^[a-z0-9.]+$", child.Path);
    }

    [Fact]
    public void Archive_is_a_soft_delete_and_idempotent()
    {
        var unit = new OrgUnit { Code = "X", Name = "X" };
        var by = Guid.NewGuid();
        var at = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        unit.Archive(by, at);
        unit.Archive(Guid.NewGuid(), at.AddDays(1));
        Assert.True(unit.IsDeleted);
        Assert.Equal(by, unit.DeletedBy);
        Assert.Equal(at, unit.DeletedAtUtc);
    }

    [Theory]
    [InlineData(29, true)]
    [InlineData(31, false)]
    public void Session_expires_after_idle_timeout(int idleMinutes, bool active)
    {
        var now = DateTime.UtcNow;
        var session = new UserSession { LastSeenAtUtc = now.AddMinutes(-idleMinutes) };
        Assert.Equal(active, session.IsActive(now, TimeSpan.FromMinutes(30)));
    }

    [Fact]
    public void Revoked_session_is_never_active()
    {
        var now = DateTime.UtcNow;
        var session = new UserSession { LastSeenAtUtc = now, RevokedAtUtc = now };
        Assert.False(session.IsActive(now, TimeSpan.FromMinutes(30)));
    }

    [Theory]
    [InlineData(0, 500, 1, 100)]
    [InlineData(3, 10, 3, 10)]
    [InlineData(-1, 0, 1, 1)]
    public void Page_request_is_clamped_to_100(int page, int size, int expectedPage, int expectedSize)
    {
        var p = new PageRequest(page, size);
        Assert.Equal(expectedPage, p.SafePage);
        Assert.Equal(expectedSize, p.SafeSize);
    }

    [Fact]
    public void Catalog_seed_has_unique_codes_and_flags_sensitive_categories()
    {
        Assert.Equal(CatalogSeed.Items.Count, CatalogSeed.Items.Select(i => (i.Catalog, i.Code)).Distinct().Count());
        Assert.Contains(CatalogSeed.Items, i => i.Code == "DC-SAL" && i.IsSensitive);
        Assert.Contains(CatalogSeed.Items, i => i.Code == "DC-BIO" && i.IsSensitive);
        Assert.DoesNotContain(CatalogSeed.Items, i => i.Catalog == Catalogs.Catalogs.DataCategory && i.Code == "DC-CON" && i.IsSensitive);
    }
}
