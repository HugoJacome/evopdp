# SPEC — EvoPDP (EvoWeb GRC – Protección de Datos)

> Versión 0.1 · 9 de diciembre de 2026 · Estado: **para aprobación de Hugo Jácome**
> Fuente funcional: *EvoPDP – Manual de usuario v0.1* (https://claude.ai/artifact/9yCpaht7GBLqBADWWomSZD, PDF en `manual/EvoPDP_Manual_de_Usuario_v0.1.pdf`).
> Fuentes contractuales: TdR TDR-HGPT-26-04, Aclaratoria 30-nov-2026, Proforma EVW-PRF-2026-051 y su Ficha técnica.
> Modelo de datos: `spec/MODELO-DATOS.md`.

## 1. Objetivo

Plataforma web SaaS multientidad para que una institución gestione su cumplimiento de la LOPDP, su seguridad de la información (ISO/IEC 27001:2022 + EGSI v3) y sus riesgos, y lo demuestre con reportes y evidencias íntegras.

- **Primer cliente:** H. Gobierno Provincial de Tungurahua (ínfima cuantía, 12 meses, implementación en 60 días laborables, acceso desde el día 5).
- **Usuarios:** los seis roles del manual (Administrador de entidad, DPD, OSI, Dueño de proceso, Auditor, Consulta) más el rol interno `PlatformOperator` de EvoWeb (alta de entidades, soporte; sin acceso a contenido salvo autorización registrada).
- **Éxito de negocio:** la Prefectura recorre en una demo el flujo de la sección 4 del manual (Excel → RAT → riesgos → controles → informe) y cada fila de la tabla de trazabilidad (sección 5) se puede demostrar en pantalla.

## 2. Supuestos (corregir antes de aprobar)

1. **.NET 10 LTS en lugar de .NET 9 (confirmado 9-dic-2026).** .NET 9 terminó su soporte el 10-nov-2026; .NET 10 LTS tiene soporte hasta noviembre de 2028 y cumple la "vigencia tecnológica" (art. 69 RGLOSNCP) que exige el TdR.
2. **Frontend:** Blazor Web App con componentes **WebAssembly** + MudBlazor, servido por el mismo host que la API (`pdp.evowebec.com` y `/api`). La interfaz solo conoce el proyecto `Shared` (contratos). Autenticación por cookie segura de mismo sitio (HttpOnly, Secure, SameSite=Strict) + antiforgery; sin JWT en el navegador.
3. **Almacenamiento de evidencias:** abstracción `IFileStore`; implementación inicial en volumen local del VPS con cifrado AES-GCM por archivo y hash SHA-256. Se descarta MinIO por su cambio de modelo de distribución en 2025; se puede cambiar a un S3 compatible sin tocar el dominio.
4. **Correo saliente:** SMTP del buzón de EvoWeb en Hostinger (o Resend) detrás de `IEmailSender`, con Outbox.
5. **Plazos legales por defecto** (configurables por entidad, a validar por abogado): ARCO+ 15 días; brechas 5 días a la SPDP; tipo de día (hábil/calendario) configurable.
6. **Idioma:** UI, mensajes y reportes en español (Ecuador); código, tablas y API en inglés.
7. **Zona horaria por entidad:** `America/Guayaquil` por defecto; todo se guarda en UTC.
8. **Sin datos personales reales** en semillas, pruebas, capturas ni demos. La semilla de demo reutiliza los datos ficticios del manual.

## 3. Mapa de capacidades (módulos)

| Id de módulo | Responsabilidad | Depende de | Manual |
|---|---|---|---|
| `platform` | Entidades (tenants), planes, operador EvoWeb, configuración, parámetros, calendario | — | 3.11 |
| `identity` | Usuarios, roles, permisos por módulo y unidad, 2FA TOTP, bloqueo, sesiones, invitaciones | platform | 2, 3.10 |
| `audit-trail` | Bitácora inmutable (solo inserción) de toda acción | identity | 3.10 |
| `org` | Estructura orgánica (árbol de unidades) y procesos | identity | 3.2 |
| `catalogs` | Catálogos editables: categorías de datos/titulares, tipos de activo, amenazas, vulnerabilidades, clasificaciones, bases legales | platform | 3.11 |
| `files` | Evidencias y documentos: almacenamiento cifrado, hash, versiones, vigencia | identity | 3.9 |
| `ropa` | RAT: actividades, versiones, aprobación, importación desde Excel | org, catalogs, files | 3.3, 4 |
| `assets` | Activos de información, clasificación, valoración CID | org, catalogs | 3.4 |
| `risk` | Metodologías, riesgos, evaluación inherente/residual, mapa de calor, evaluación por actividad, EIPD | ropa, assets, catalogs | 3.5 |
| `controls` | Catálogo ISO 27001:2022 + EGSI, SoA, planes de tratamiento y acciones | risk, files | 3.6 |
| `assurance` | Auditorías, listas de verificación, hallazgos, acciones correctivas | controls, ropa | 3.7 |
| `rights` | Solicitudes ARCO+ con plazos y semáforo | ropa, platform | 3.8 |
| `breaches` | Brechas, reloj de notificación, notificaciones | ropa, assets, risk | 3.8 |
| `compliance` | Índice de cumplimiento, tablero, mis tareas, vencimientos | todos los anteriores | 3.1 |
| `reporting` | Reportes PDF (QuestPDF) y Excel (ClosedXML) con hash y código de verificación | todos los anteriores | 3.9 |
| `notifications` | Alertas y resumen semanal por correo (Outbox) | platform, identity | 3.11 |
| `data-export` | Exportación completa/por módulo (ZIP: CSV, Excel, JSON, PDF, evidencias, bitácora, índice) | todos | 3.11 |

Orden de construcción: `platform → identity → audit-trail → org → catalogs → files → ropa → assets → risk → controls → assurance → rights → breaches → compliance → reporting → notifications → data-export`.

## 4. Requisitos funcionales y criterios de aceptación

Cada criterio se verifica con una prueba automatizada (A = aceptación por API con Testcontainers; U = unitaria de dominio) o en la demo (D).

### 4.1 platform / identity / audit-trail
- AC-ID-01 (A) Ingreso con correo + contraseña (≥ 12 caracteres, verificación contra lista de contraseñas filtradas local) y TOTP de 6 dígitos (RFC 6238, ventana ±1).
- AC-ID-02 (A) Roles Administrador, DPD, OSI y Auditor no acceden a ningún endpoint de negocio hasta configurar 2FA (respuesta `2fa_required`).
- AC-ID-03 (A) 5 intentos fallidos → bloqueo 15 min (parámetros por entidad) y evento `LoginLockedOut` en bitácora + aviso al administrador.
- AC-ID-04 (A) 10 códigos de recuperación de un solo uso, guardados solo como hash.
- AC-ID-05 (A) Sesión expira tras 30 min de inactividad (configurable); cierre de sesión revoca la cookie en servidor.
- AC-ID-06 (A) Permisos = rol × módulo × acción (View, Edit, Approve, Export) × alcance (entidad o lista de unidades con sus descendientes). La matriz de la sección 2 del manual es la semilla de los roles predefinidos.
- AC-ID-07 (A) **Aislamiento entre entidades:** un usuario de la entidad X que pide por id, listado, búsqueda, reporte o exportación recursos de Y recibe 404. Prueba obligatoria por cada módulo.
- AC-ID-08 (A) Segregación: quien envía una versión del RAT o un plan no puede aprobarla (`self_approval_forbidden`).
- AC-AT-01 (A) Toda escritura, aprobación, exportación, ingreso e ingreso fallido genera una fila en `audit_entries` con usuario, IP, módulo, acción, entidad afectada y diff (campos sensibles enmascarados).
- AC-AT-02 (A) El rol de base de datos de la aplicación no tiene `UPDATE`/`DELETE` sobre `audit_entries` (verificado en prueba); cada fila encadena el hash de la anterior por entidad (`prev_hash`) y existe un verificador de cadena.

### 4.2 org / catalogs / files
- AC-ORG-01 (A) Árbol de unidades con `parent_id`, ruta materializada (`ltree`) y procesos por unidad; mover una unidad mantiene descendientes.
- AC-ORG-02 (A) Importación de unidades desde Excel con vista previa, errores por fila y confirmación.
- AC-CAT-01 (A) Catálogos sembrados al crear la entidad (bases legales art. 7, categorías de datos con marca de sensibles, tipos de activo, amenazas/vulnerabilidades basadas en ISO 27005/MAGERIT, 93 controles ISO 27001:2022 con número y título, catálogo EGSI v3 con correspondencia). Editables por entidad sin afectar a otras.
- AC-FILE-01 (A) Subida ≤ 25 MB (configurable), tipos permitidos por lista blanca + verificación de firma de archivo, cifrado AES-GCM en reposo, hash SHA-256 calculado en servidor, versiones sin borrar anteriores, **Verificar integridad** recalcula y compara.

### 4.3 ropa (RAT)
- AC-RAT-01 (A) Ficha con todos los campos de la sección 3.3 del manual; obligatorios validados al enviar a revisión, no al guardar borrador.
- AC-RAT-02 (A) Flujo Borrador → En revisión → Aprobada / Devuelta; una versión aprobada es inmutable; **Nueva versión** copia la aprobada; **Comparar versiones** devuelve diff campo a campo.
- AC-RAT-03 (A) Importación desde Excel (.xlsx): detección de hoja y encabezado, correspondencia sugerida por nombre y contenido, plantillas de correspondencia guardables, normalización contra catálogos, filas incompletas importadas como Borrador·Incompleta asignadas a su unidad. Con el archivo de prueba ficticio de 42 filas el resultado coincide con la sección 4 del manual.
- AC-RAT-04 (A) Dueño de proceso solo ve y edita actividades de sus unidades.

### 4.4 assets / risk
- AC-AST-01 (A) Activos con tipo, dueño, custodio, ubicación, clasificación, CID 1–5, valor = regla configurable (máximo por defecto); si `contiene datos personales` exige ≥ 1 actividad del RAT vinculada.
- AC-RSK-01 (U) Metodologías 3×3, 4×4 o 5×5 con escalas, niveles (rangos y colores), apetito y reducción por estado de control; una vigente por entidad; cambiar la vigente no recalcula riesgos ya aprobados (se guarda la metodología usada).
- AC-RSK-02 (U) Puntaje = P × I (o tabla de la entidad); nivel según rangos; residual sugerido = inherente − reducciones de controles vinculados, ajustable con justificación obligatoria.
- AC-RSK-03 (A) Mapa de calor inherente y residual con conteos por celda y lista por celda; datos idénticos a la matriz.
- AC-RSK-04 (A) Cuestionario de riesgo por actividad del RAT; resultado Alto/Crítico marca `dpia_required` y notifica al DPD.
- AC-RSK-05 (A) EIPD de 5 pasos (paso 1 prellenado desde el RAT), aprobación del DPD, PDF con hash.

### 4.5 controls / assurance
- AC-CTL-01 (A) SoA: por control aplica sí/no + justificación obligatoria, estado (No iniciado, Planificado, Parcial, Implementado, No aplica), responsable, riesgos, evidencias. Avance por tema.
- AC-CTL-02 (A) Planes con acciones, avance calculado (ponderado por esfuerzo) o manual, estados (Borrador, Aprobado, En curso, Vencido, Cerrado); **Cerrar plan** exige evidencia de cierre y todas las acciones hechas; vencido calculado por fecha.
- AC-AUD-01 (A) Auditoría con alcance, criterios, equipo, lista de verificación generada; hallazgos (NC mayor, NC menor, observación, mejora) con flujo Abierto → En tratamiento → Por verificar → Cerrado eficaz / Reabierto; solo el rol Auditor verifica y cierra.

### 4.6 rights / breaches
- AC-RGT-01 (U) Vencimiento = recepción + N días (hábiles con calendario de feriados de la entidad o calendario); semáforo verde > 5, ámbar ≤ 5, rojo vencida; **Pedir subsanación** suspende y reanuda el plazo (configurable).
- AC-RGT-02 (A) Identificación del titular cifrada (AES-GCM) + índice ciego HMAC para búsqueda exacta; listados la muestran enmascarada; ver el dato completo genera evento en bitácora.
- AC-BRC-01 (A) Reloj de notificación = detección + N días; alertas a 48 h y 24 h; borrador de notificación a la SPDP con los campos registrados; registro de envío con fecha, medio y acuse.

### 4.7 compliance / reporting / notifications / data-export
- AC-CMP-01 (U) Índice = promedio ponderado (pesos por entidad; propuesta RAT 25, riesgos 20, controles 25, planes 15, hallazgos 15) de: % RAT aprobadas y vigentes; % riesgos dentro del apetito; % controles aplicables implementados (parcial = 0,5); % acciones no vencidas; % hallazgos cerrados. Snapshot mensual para la tendencia.
- AC-REP-01 (A) Los 13 reportes del manual (3.9) en sus formatos; cada archivo lleva entidad, fecha, usuario, filtros, paginación y código de verificación; se guarda su SHA-256 y la página **Verificar** lo valida.
- AC-REP-02 (A) Excel/CSV saneados contra inyección de fórmulas (`= + - @`, tabulador, retorno).
- AC-NOT-01 (A) Alertas de vencimiento (revisiones RAT, acciones, planes, ARCO+, brechas, vigencia de documentos) y resumen semanal, vía Outbox con reintentos e idempotencia; **Probar alerta** envía correo de prueba.
- AC-EXP-01 (A) Exportación completa en segundo plano: ZIP con CSV + Excel + JSON por módulo, PDF de reportes principales, evidencias con hash, bitácora completa e `indice.json` con el diccionario de campos; enlace de un solo uso válido 24 h que exige sesión con 2FA; registrada en bitácora.

### 4.8 Requisitos no funcionales
- RNF-01 Disponibilidad objetivo 99,5 % mensual (sin SLA contractual mayor al de la ficha); página de estado simple.
- RNF-02 Respaldos: `pg_dump` diario cifrado + evidencias, retención 7 días en el VPS y copia fuera del servidor; prueba de restauración mensual documentada.
- RNF-03 Rendimiento: listados paginados (máx. 100) < 500 ms p95 con 10 000 registros por entidad; tablero < 1 s.
- RNF-04 Seguridad: HTTPS (Caddy, HSTS), cabeceras CSP/X-Frame-Options/Referrer-Policy, rate limiting en ingreso, Argon2id/PBKDF2 de ASP.NET Identity v3, secretos solo en variables de entorno/Docker secrets, Row Level Security en PostgreSQL como segunda barrera.
- RNF-05 Accesibilidad: NTE INEN-ISO/IEC 40500 (WCAG 2.x AA) en las pantallas del manual; Lighthouse accesibilidad ≥ 90.
- RNF-06 Interfaz adaptable desde 360 px; 7 estados por vista (carga, vacío, error, foco, éxito, etc.) según `evoweb-design-system`.

## 5. Arquitectura y stack

| Capa | Tecnología |
|---|---|
| Runtime | .NET 10 LTS (C# 14) — confirmado por Hugo el 9-dic-2026 |
| API | ASP.NET Core Minimal APIs, `TypedResults`, FluentValidation, ProblemDetails en español |
| Dominio/Aplicación | Clean Architecture: `Domain ← Application ← Infrastructure ← Api`; `Result<T>` para flujos esperados |
| Datos | EF Core 10 + Npgsql, PostgreSQL 16, `ltree`, `citext`; filtros globales por `TenantId` + RLS (`app.tenant_id` por sesión) |
| Identidad | ASP.NET Core Identity (claves Guid), TOTP nativo, cookie de autenticación |
| Interfaz | Blazor Web App (WebAssembly) + MudBlazor, `MudTheme` EvoWeb (tokens del Anexo A del manual) |
| Reportes | QuestPDF (licencia Community), ClosedXML |
| Importación Excel | ClosedXML |
| Trabajos en segundo plano | `BackgroundService` + tabla `jobs`/Outbox en PostgreSQL (sin dependencias extra) |
| Registro | Serilog (consola JSON) con `TenantId`, `UserId`, `TraceId`; sin datos personales |
| Despliegue | Docker Compose en VPS Hostinger: `caddy` (TLS automático), `app` (API + WASM), `worker`, `postgres:16`, `backup` |
| CI | GitHub Actions: build, `dotnet format --verify-no-changes`, pruebas, `has-pending-model-changes`, imagen Docker |

## 6. Comandos

```bash
# Desarrollo
docker compose -f deploy/compose.dev.yml up -d postgres
dotnet run --project src/EvoPdp.Api

# Compilación y calidad
dotnet build EvoPdp.sln -warnaserror
dotnet format EvoPdp.sln --verify-no-changes

# Pruebas (requiere Docker para Testcontainers)
dotnet test EvoPdp.sln --collect:"XPlat Code Coverage"

# Migraciones
dotnet ef migrations add <Nombre> --project src/EvoPdp.Infrastructure --startup-project src/EvoPdp.Api
dotnet ef migrations has-pending-model-changes --project src/EvoPdp.Infrastructure --startup-project src/EvoPdp.Api
dotnet ef migrations script --idempotent --project src/EvoPdp.Infrastructure --startup-project src/EvoPdp.Api

# Semilla de demo (datos ficticios del manual)
dotnet run --project src/EvoPdp.Api -- seed-demo --tenant demo-tungurahua

# Producción
docker compose -f deploy/compose.prod.yml up -d --build
```

## 7. Estructura del repositorio

```
EvoPdp.sln
Directory.Build.props        → Nullable, TreatWarningsAsErrors, analizadores
CLAUDE.md                    → reglas del repo
docs/SPEC.md, docs/MODELO-DATOS.md, docs/DESIGN.md, docs/adr/
src/
  EvoPdp.Domain/             → entidades, value objects, reglas (sin dependencias)
  EvoPdp.Application/        → casos de uso por módulo, validadores, puertos (interfaces)
  EvoPdp.Infrastructure/     → EF Core, migraciones, RLS, archivos, correo, reportes, Excel
  EvoPdp.Api/                → Minimal APIs por módulo, auth, host de la app WASM, CLI de semillas
  EvoPdp.Shared/             → DTO y contratos compartidos con la interfaz
  EvoPdp.Web/                → Blazor WebAssembly + MudBlazor
  EvoPdp.Worker/             → Outbox, alertas, exportaciones, snapshots
tests/
  EvoPdp.Domain.Tests/       → xUnit, reglas puras (riesgo, plazos, índice)
  EvoPdp.Api.Tests/          → aceptación con WebApplicationFactory + Testcontainers (PostgreSQL 16)
  EvoPdp.Web.Tests/          → bUnit para componentes clave
  fixtures/                  → Excel ficticio RAT_preliminar_2026.xlsx, etc.
deploy/
  compose.dev.yml, compose.prod.yml, Caddyfile, backup/
```

Organización interna por módulo (vertical slice): `Application/Ropa/...`, `Api/Endpoints/RopaEndpoints.cs`, `Web/Pages/Ropa/...`.

## 8. Estilo de código

```csharp
// Api/Endpoints/RopaEndpoints.cs
public static class RopaEndpoints
{
    public static RouteGroupBuilder MapRopa(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/ropa").WithTags("RAT").RequireAuthorization();
        g.MapPost("/{id:guid}/approve", ApproveAsync).RequirePermission(Module.Ropa, Permission.Approve);
        return g;
    }

    private static async Task<Results<NoContent, NotFound, Conflict<ProblemDetails>>> ApproveAsync(
        Guid id, ApproveActivityVersion handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result switch
        {
            { IsSuccess: true } => TypedResults.NoContent(),
            { Error: "not_found" } => TypedResults.NotFound(),
            var r => TypedResults.Conflict(Problems.From(r.Error)) // "self_approval_forbidden", "incomplete_activity"
        };
    }
}
```

- Código, nombres de tablas y rutas en inglés; textos de UI, errores y reportes en español.
- Tablas y columnas en `snake_case` (convención Npgsql); C# en PascalCase.
- Sin `AppDbContext` en endpoints; proyección a DTO con `AsNoTracking()`; listas con `PagedResult<T>`.
- Métodos < 40 líneas, `async` con `CancellationToken`, sin `.Result`.

## 9. Estrategia de pruebas

- **Dominio (xUnit):** cálculo de riesgo, niveles y apetito, residual sugerido, plazos hábiles con feriados, semáforos, índice de cumplimiento, flujo de estados del RAT, planes y hallazgos.
- **Aceptación (Testcontainers PostgreSQL 16):** un archivo de prueba por criterio `AC-*`; suite obligatoria de aislamiento entre entidades por módulo; RLS activa en las pruebas.
- **Interfaz (bUnit):** tablero, ficha RAT, mapa de calor, asistente de importación.
- **Contrato de reportes:** PDF/Excel generados con datos de semilla, verificando contenido clave y hash.
- **Cobertura:** ≥ 80 % en Domain y Application.
- **Cada fase termina con pruebas en verde y una demo corta** (regla de Hugo).

## 10. Fases (ajustadas a la meta de demo en ~2 semanas)

| Fase | Duración | Módulos | Demo de cierre |
|---|---|---|---|
| 0. Especificación | Hecho al aprobar | SPEC, modelo de datos, manual | Este documento |
| 1. Base | 4 días | platform, identity (2FA), audit-trail, org, catálogos semilla, despliegue en `pdp.evowebec.com` | Ingreso con 2FA, árbol de la Prefectura, bitácora |
| 2. RAT + activos | 4 días | files, ropa (con importación Excel), assets | Importar el Excel ficticio de 42 filas y aprobar una actividad |
| 3a. Riesgos básicos + tablero | 2 días | risk (metodología 5×5, matriz, mapa de calor), compliance básico | **Demo navegable (hito de 2 semanas)** |
| 3b. Riesgos completos | 3 días | cuestionario por actividad, EIPD, catálogo de amenazas | EIPD de videovigilancia |
| 4. Controles y tratamiento | 5 días | controls (SoA, planes, evidencias) | SoA y PT-2026-014 |
| 5. Auditorías + reportes | 5 días | assurance, reporting | Informe ejecutivo PDF con hash |
| 6. ARCO+, brechas, alertas, exportación | 5 días | rights, breaches, notifications, data-export | Solicitud de acceso y reloj de brecha |
| 7. Endurecimiento | 3 días | auditoría `evoweb-auditoria` + `security-audit`, accesibilidad, rendimiento, manual de administrador | Informe técnico de cumplimiento |

## 11. Límites

- **Siempre:** pruebas en verde antes de cada commit; prueba de aislamiento entre entidades en cada módulo nuevo; registrar en bitácora; datos ficticios en semillas; migraciones con `Down` y revisión del SQL; textos de UI en español.
- **Preguntar antes:** cambiar el modelo de datos aprobado; agregar dependencias NuGet fuera de las listadas; cambiar plazos legales por defecto; desplegar en producción o tocar el DNS; cualquier acción sobre datos reales de una entidad.
- **Nunca:** WordPress; datos personales reales en ejemplos, pruebas o capturas; secretos en el repositorio; `IgnoreQueryFilters()` sin comentario justificado; borrar físicamente registros de negocio o de bitácora; desactivar o saltar pruebas para pasar CI.

## 12. Criterios de éxito del producto

1. Todos los `AC-*` con prueba automatizada en verde.
2. La demo del flujo de la sección 4 del manual corre de punta a punta con la semilla ficticia.
3. Cada una de las 23 filas de la tabla de trazabilidad del TdR (manual, sección 5) y los 7 compromisos de la ficha técnica se demuestran en pantalla.
4. Auditoría de seguridad sin hallazgos críticos ni altos abiertos.
5. Restauración de respaldo probada y documentada.

## 13. Preguntas abiertas

1. ~~.NET 10 LTS en vez de .NET 9~~ — resuelto: .NET 10 LTS.
2. **Repositorio GitHub** para el código: nombre y si lo creo privado en tu cuenta (`HugoJacome/evopdp`).
3. Plazos legales por defecto (15 y 5 días) y si son días hábiles: validar con abogado.
4. Pesos del índice de cumplimiento (propuesta en AC-CMP-01).
5. Correo saliente: buzón SMTP de Hostinger de EvoWeb o Resend.
6. Acceso SSH al VPS de Hostinger y dominio `pdp.evowebec.com` (DNS) para la fase 1.
7. Nombre visible: «EvoPDP» en la app y «EvoWeb GRC – Protección de Datos» en reportes (propuesta).
