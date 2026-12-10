# CLAUDE.md — reglas del repositorio EvoPDP

Lee primero `docs/SPEC.md` (aprobado) y `docs/MODELO-DATOS.md`. Si una decisión cambia, actualiza el SPEC antes que el código.

## Comandos
```bash
docker compose -f deploy/compose.dev.yml up -d postgres      # PostgreSQL 16 local
dotnet run --project src/EvoPdp.Api                          # API + interfaz WASM (aplica migraciones en Development)
dotnet run --project src/EvoPdp.Api -- seed-demo --tenant demo-tungurahua
dotnet build EvoPdp.sln                                      # advertencias = errores
dotnet format EvoPdp.sln --verify-no-changes
dotnet test EvoPdp.sln                                       # requiere Docker (Testcontainers)
dotnet tool restore && dotnet ef migrations add <Nombre> --project src/EvoPdp.Infrastructure --startup-project src/EvoPdp.Infrastructure --output-dir Persistence/Migrations
```

## Arquitectura
- `Domain ← Application ← Infrastructure ← Api`; `Web` (Blazor WASM) solo conoce `Shared`.
- Endpoints = mapeo HTTP ⇄ servicios. **Nunca** `AppDbContext` en un endpoint.
- Flujos esperados devuelven `Result` con códigos `snake_case`; `Problems` los traduce a ProblemDetails en español.
- Código en inglés; UI, errores y reportes en español. Tablas y columnas en `snake_case`.

## Multientidad (dos barreras, obligatorias)
1. Filtro global EF por `TenantId` (+ `!IsDeleted`) y guarda en `SaveChangesAsync` que rechaza escrituras de otra entidad.
2. Row Level Security en PostgreSQL: la app se conecta como `evopdp_app` (sin `BYPASSRLS`, no dueño de tablas) y
   `TenantConnectionInterceptor` fija `app.tenant_id` al abrir cada conexión.
- El tenant sale **solo** de la cookie autenticada (o del flujo de ingreso). Nunca de header, body o query.
- Excepción justificada: `auth_tenant_for_email()` (SECURITY DEFINER) es la única consulta que cruza entidades; devuelve
  solo el `tenant_id` de un correo para que el ingreso fije el contexto. Por eso el correo es único en toda la plataforma.
- Migraciones y aprovisionamiento de entidades usan `ConnectionStrings:Admin` (dueño); nunca desde una petición web.
- Cada módulo nuevo agrega su prueba de aislamiento (404 por id, listado, búsqueda, reporte y exportación).

## Bitácora
- `audit_entries` es solo inserción (sin UPDATE/DELETE para `evopdp_app`) y un trigger encadena `hash`/`prev_hash` por entidad.
- Toda entidad con `[AuditModule]` se audita sola al guardar; eventos explícitos con `IAuditTrail.Record`.
- Nunca datos personales en claro ni secretos en `diff`: usar `[Sensitive]`.

## Seguridad
- Cookie `__Host-evopdp` HttpOnly, Secure, SameSite=Strict; sesión en servidor (`sessions`) con expiración por inactividad.
- Peticiones no GET a `/api` exigen el header `X-EvoPdp-Client` (defensa CSRF) — el cliente WASM lo envía siempre.
- 2FA TOTP obligatorio para Administrador, DPD, OSI y Auditor (`2fa_required` hasta configurarlo).
- Contraseñas ≥ 12 caracteres y fuera de la lista local de contraseñas comunes.

## Límites
- Siempre: pruebas en verde antes de commit; solo datos ficticios (dominio `ejemplo.gob.ec`).
- Preguntar antes: cambios al modelo de datos fuera del SPEC, paquetes NuGet nuevos, despliegue a producción/DNS, datos reales.
- Nunca: WordPress, datos personales reales, secretos en el repo, borrados físicos, saltarse u omitir pruebas.
