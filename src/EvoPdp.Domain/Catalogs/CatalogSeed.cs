namespace EvoPdp.Domain.Catalogs;

/// <summary>
/// Catalogs seeded when a tenant is created. Every tenant gets its own editable copy.
/// Legal texts are an AI-prepared technical draft and must be validated by a lawyer before go-live.
/// ISO/IEC 27001:2022 Annex A and EGSI v3 catalogs belong to the controls module (phase 4).
/// </summary>
public static class CatalogSeed
{
    public sealed record Item(string Catalog, string Code, string Name, bool IsSensitive = false, string? Description = null);

    public static readonly IReadOnlyList<Item> Items =
    [
        // Legal bases for processing (LOPDP). Article numbers intentionally omitted until legal review.
        new(Catalogs.LegalBasis, "LB-CON", "Consentimiento del titular"),
        new(Catalogs.LegalBasis, "LB-OBL", "Cumplimiento de una obligación legal"),
        new(Catalogs.LegalBasis, "LB-JUD", "Orden judicial"),
        new(Catalogs.LegalBasis, "LB-PUB", "Misión de interés público o ejercicio de poderes públicos"),
        new(Catalogs.LegalBasis, "LB-CTR", "Ejecución de un contrato o medidas precontractuales"),
        new(Catalogs.LegalBasis, "LB-VIT", "Protección de intereses vitales"),
        new(Catalogs.LegalBasis, "LB-LEG", "Interés legítimo del responsable o de un tercero"),

        new(Catalogs.DataCategory, "DC-ID", "Identificación (nombres, número de cédula)"),
        new(Catalogs.DataCategory, "DC-CON", "Contacto (correo, teléfono, dirección)"),
        new(Catalogs.DataCategory, "DC-LAB", "Laborales y profesionales"),
        new(Catalogs.DataCategory, "DC-ECO", "Económicos y financieros"),
        new(Catalogs.DataCategory, "DC-ACA", "Académicos"),
        new(Catalogs.DataCategory, "DC-IMG", "Imagen y voz"),
        new(Catalogs.DataCategory, "DC-LOC", "Localización"),
        new(Catalogs.DataCategory, "DC-SAL", "Salud", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-BIO", "Biométricos", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-GEN", "Genéticos", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-ETN", "Origen étnico", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-REL", "Creencias religiosas o filosóficas", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-POL", "Opiniones políticas o afiliación", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-SIN", "Afiliación sindical", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-SEX", "Orientación sexual o identidad de género", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-JUD", "Antecedentes judiciales o penales", IsSensitive: true),
        new(Catalogs.DataCategory, "DC-DIS", "Discapacidad", IsSensitive: true),

        new(Catalogs.SubjectCategory, "SC-SER", "Servidores públicos"),
        new(Catalogs.SubjectCategory, "SC-CIU", "Ciudadanos usuarios de servicios"),
        new(Catalogs.SubjectCategory, "SC-PRO", "Proveedores y contratistas"),
        new(Catalogs.SubjectCategory, "SC-POS", "Postulantes"),
        new(Catalogs.SubjectCategory, "SC-BEN", "Beneficiarios de programas sociales"),
        new(Catalogs.SubjectCategory, "SC-MEN", "Niñas, niños y adolescentes"),
        new(Catalogs.SubjectCategory, "SC-VIS", "Visitantes"),

        new(Catalogs.AssetType, "AT-INF", "Información"),
        new(Catalogs.AssetType, "AT-SW", "Software y aplicaciones"),
        new(Catalogs.AssetType, "AT-HW", "Hardware"),
        new(Catalogs.AssetType, "AT-RED", "Redes y comunicaciones"),
        new(Catalogs.AssetType, "AT-SRV", "Servicios"),
        new(Catalogs.AssetType, "AT-PER", "Personal"),
        new(Catalogs.AssetType, "AT-INS", "Instalaciones"),
        new(Catalogs.AssetType, "AT-SOP", "Soportes de información"),

        new(Catalogs.Classification, "CL-PUB", "Pública"),
        new(Catalogs.Classification, "CL-INT", "Uso interno"),
        new(Catalogs.Classification, "CL-RES", "Reservada"),
        new(Catalogs.Classification, "CL-CON", "Confidencial"),

        new(Catalogs.RecipientType, "RT-INT", "Unidad interna"),
        new(Catalogs.RecipientType, "RT-PUB", "Otra entidad pública"),
        new(Catalogs.RecipientType, "RT-ENC", "Encargado del tratamiento"),
        new(Catalogs.RecipientType, "RT-BAN", "Entidad financiera"),
        new(Catalogs.RecipientType, "RT-JUD", "Autoridad judicial o de control"),

        new(Catalogs.Threat, "TH-FUE", "Fuego"),
        new(Catalogs.Threat, "TH-AGU", "Daños por agua"),
        new(Catalogs.Threat, "TH-ELE", "Corte de suministro eléctrico"),
        new(Catalogs.Threat, "TH-HW", "Avería de equipos"),
        new(Catalogs.Threat, "TH-ERR", "Errores de los usuarios"),
        new(Catalogs.Threat, "TH-CFG", "Errores de configuración"),
        new(Catalogs.Threat, "TH-ACC", "Acceso no autorizado"),
        new(Catalogs.Threat, "TH-MAL", "Código malicioso"),
        new(Catalogs.Threat, "TH-RAN", "Secuestro de datos (ransomware)"),
        new(Catalogs.Threat, "TH-PHI", "Suplantación por correo (phishing)"),
        new(Catalogs.Threat, "TH-FUG", "Fuga o divulgación de información"),
        new(Catalogs.Threat, "TH-ROB", "Robo o pérdida de equipos o soportes"),
        new(Catalogs.Threat, "TH-ABU", "Abuso de privilegios"),
        new(Catalogs.Threat, "TH-DEN", "Denegación de servicio"),
        new(Catalogs.Threat, "TH-PRO", "Incumplimiento de un proveedor"),

        new(Catalogs.Vulnerability, "VU-PAT", "Falta de parches o actualizaciones"),
        new(Catalogs.Vulnerability, "VU-CON", "Contraseñas débiles o compartidas"),
        new(Catalogs.Vulnerability, "VU-RES", "Ausencia de respaldos probados"),
        new(Catalogs.Vulnerability, "VU-CAP", "Falta de capacitación"),
        new(Catalogs.Vulnerability, "VU-ACC", "Control de acceso insuficiente"),
        new(Catalogs.Vulnerability, "VU-CIF", "Información sin cifrar"),
        new(Catalogs.Vulnerability, "VU-REG", "Falta de registros de actividad"),
        new(Catalogs.Vulnerability, "VU-FIS", "Protección física insuficiente"),
        new(Catalogs.Vulnerability, "VU-CTR", "Contratos sin cláusulas de protección de datos"),
        new(Catalogs.Vulnerability, "VU-OBS", "Sistemas obsoletos sin soporte"),
    ];
}
