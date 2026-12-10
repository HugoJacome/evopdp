using System.Security.Cryptography;
using EvoPdp.Application.Abstractions;
using EvoPdp.Application.Platform;
using EvoPdp.Domain.Identity;
using EvoPdp.Domain.Org;
using EvoPdp.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Api.Cli;

/// <summary>
/// Demo tenant with the fictitious data used in the user manual. No real personal data: every person is invented
/// and every e-mail uses the reserved domain ejemplo.gob.ec.
/// </summary>
public sealed class DemoSeeder(TenantProvisioner provisioner, IAppDbContext db, UserAdminService users)
{
    private static readonly (string Code, string Name, string Type, string? Parent)[] Units =
    [
        ("PRE", "Prefectura", "prefectura", null),
        ("CGAF", "Coordinación General Administrativa Financiera", "coordinacion", "PRE"),
        ("DTH", "Dirección de Talento Humano", "direccion", "CGAF"),
        ("DAD", "Dirección Administrativa", "direccion", "CGAF"),
        ("DFI", "Dirección Financiera", "direccion", "CGAF"),
        ("DTI", "Dirección de Tecnologías de la Información", "direccion", "CGAF"),
        ("DPL", "Dirección de Planificación", "direccion", "PRE"),
        ("PSI", "Procuraduría Síndica", "direccion", "PRE"),
        ("DCO", "Dirección de Comunicación", "direccion", "PRE"),
        ("SGE", "Secretaría General", "direccion", "PRE"),
        ("DDS", "Dirección de Desarrollo Social", "direccion", "PRE"),
        ("DOP", "Dirección de Obras Públicas", "direccion", "PRE"),
        ("DAM", "Dirección de Ambiente", "direccion", "PRE"),
        ("UNO", "Unidad de Nómina", "unidad", "DTH"),
        ("USE", "Unidad de Seguridad de la Información", "unidad", "DTI"),
    ];

    private static readonly (string Code, string Name, string Type, string Unit)[] ProcessSeed =
    [
        ("P-DTH-01", "Nómina y remuneraciones", "apoyo", "UNO"),
        ("P-DTH-02", "Selección y contratación de personal", "apoyo", "DTH"),
        ("P-DTI-01", "Gestión de usuarios y accesos", "apoyo", "DTI"),
        ("P-DTI-02", "Respaldos y recuperación", "apoyo", "DTI"),
        ("P-DFI-01", "Pagos a proveedores", "apoyo", "DFI"),
        ("P-SGE-01", "Gestión documental y archivo", "apoyo", "SGE"),
        ("P-DDS-01", "Programas sociales y beneficiarios", "agregador_valor", "DDS"),
        ("P-DCO-01", "Comunicación y redes sociales", "asesoria", "DCO"),
        ("P-DOP-01", "Fiscalización de obras", "agregador_valor", "DOP"),
    ];

    private static readonly (string Email, string Name, string Position, string Role, string Unit)[] People =
    [
        ("paola.cueva@ejemplo.gob.ec", "Paola Cueva", "Analista de plataformas", SystemRoles.Admin, "DTI"),
        ("carla.mena@ejemplo.gob.ec", "Carla Mena", "Delegada de Protección de Datos", SystemRoles.Dpo, "PRE"),
        ("diego.paredes@ejemplo.gob.ec", "Diego Paredes", "Oficial de Seguridad de la Información", SystemRoles.Ciso, "USE"),
        ("sofia.ruiz@ejemplo.gob.ec", "Sofía Ruiz", "Directora de Talento Humano", SystemRoles.ProcessOwner, "DTH"),
        ("andres.toapanta@ejemplo.gob.ec", "Andrés Toapanta", "Auditor interno", SystemRoles.Auditor, "PRE"),
        ("luis.freire@ejemplo.gob.ec", "Luis Freire", "Asesor de Prefectura", SystemRoles.Viewer, "PRE"),
    ];

    public async Task<string> SeedAsync(string slug, string? password, CancellationToken ct)
    {
        password ??= "Demo-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
        await provisioner.ProvisionAsync(slug, "Gobierno Provincial (entidad de demostración)", null, ct);
        if (await db.OrgUnits.AnyAsync(ct))
        {
            return "(sin cambios: la entidad ya tenía datos)";
        }

        var byCode = new Dictionary<string, OrgUnit>();
        foreach (var (code, name, type, parent) in Units)
        {
            var unit = new OrgUnit { Code = code, Name = name, UnitType = type };
            unit.PlaceUnder(parent is null ? null : byCode[parent]);
            byCode[code] = unit;
            db.OrgUnits.Add(unit);
        }

        await db.SaveChangesAsync(ct);
        var ids = new Dictionary<string, Guid>();
        foreach (var p in People)
        {
            var scope = p.Role == SystemRoles.ProcessOwner ? new[] { byCode[p.Unit].Id } : null;
            var result = await users.CreateAsync(new CreateUserCommand(p.Email, p.Name, p.Position, byCode[p.Unit].Id, password, [p.Role], scope), ct);
            ids[p.Unit + p.Role] = result.Value;
        }

        byCode["DTH"].HeadUserId = ids["DTH" + SystemRoles.ProcessOwner];
        foreach (var (code, name, type, unit) in ProcessSeed)
        {
            db.Processes.Add(new Process
            {
                Code = code,
                Name = name,
                ProcessType = type,
                OrgUnitId = byCode[unit].Id,
                OwnerUserId = unit is "DTH" or "UNO" ? ids["DTH" + SystemRoles.ProcessOwner] : null,
            });
        }

        await db.SaveChangesAsync(ct);
        return password;
    }
}
