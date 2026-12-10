# Modelo de datos — EvoPDP

> Versión 0.1 · 9 de diciembre de 2026 · Estado: **para aprobación** · Acompaña a `SPEC.md`.
> PostgreSQL 16 · EF Core 10 · nombres en `snake_case` · claves `uuid` (UUIDv7 generados en la app) · fechas `timestamptz` en UTC.

## 1. Convenciones comunes

**Columnas base de toda tabla de negocio (`BaseEntity`)**

| Columna | Tipo | Nota |
|---|---|---|
| `id` | uuid PK | UUIDv7 (ordenable por tiempo) |
| `tenant_id` | uuid NOT NULL FK → `tenants` | Primera columna de todo índice compuesto |
| `created_at_utc`, `created_by` | timestamptz, uuid | |
| `updated_at_utc`, `updated_by` | timestamptz, uuid | |
| `is_deleted`, `deleted_at_utc`, `deleted_by` | bool, timestamptz, uuid | Borrado lógico (archivar); nunca `DELETE` físico |
| `xmin` | xid (sistema) | Token de concurrencia optimista |

**Multientidad (dos barreras)**
1. Filtro global EF `tenant_id = @current && !is_deleted` + guarda en `SaveChangesAsync` que rechaza escrituras de otro tenant.
2. Row Level Security en cada tabla: `USING (tenant_id = current_setting('app.tenant_id')::uuid)`. La conexión fija `app.tenant_id` al abrir el contexto (interceptor). El rol `evopdp_app` no es dueño de las tablas ni tiene `BYPASSRLS`.

**Índices estándar:** todas las FK; `(tenant_id, code)` único donde hay código visible; índices parciales `WHERE is_deleted = false`.

**Datos sensibles:** columnas `*_enc` (bytea, AES-GCM con clave por entidad derivada de una clave maestra en secreto) + `*_bidx` (bytea, HMAC-SHA256) para búsqueda exacta.

**Códigos visibles** (`RAT-DTH-003`, `R-017`, `PT-2026-014`…): tabla `sequences (tenant_id, scope, year, next_value)` con reserva atómica `UPDATE … RETURNING`.

## 2. Diagrama de relaciones principales

```mermaid
erDiagram
  tenants ||--o{ org_units : tiene
  org_units ||--o{ org_units : "padre de"
  org_units ||--o{ processes : tiene
  org_units ||--o{ processing_activities : "dueña de"
  processes ||--o{ processing_activities : agrupa
  processing_activities ||--o{ activity_versions : versiona
  processing_activities }o--o{ assets : "activity_assets"
  processing_activities ||--o{ activity_risk_assessments : evalua
  processing_activities ||--o{ dpias : "EIPD"
  assets }o--o{ risks : "risk_assets"
  processing_activities }o--o{ risks : "risk_activities"
  risks }o--o{ controls : "risk_controls"
  risks }o--o{ treatment_plans : "plan_risks"
  treatment_plans ||--o{ plan_actions : tiene
  controls ||--o{ soa_entries : "aplicabilidad"
  audits ||--o{ findings : tiene
  findings ||--o{ corrective_actions : tiene
  rights_requests }o--o{ processing_activities : involucra
  breaches }o--o{ processing_activities : afecta
  files ||--o{ file_links : "evidencia de"
  users ||--o{ user_roles : tiene
  roles ||--o{ role_permissions : tiene
```

## 3. Tablas por módulo

### platform
| Tabla | Columnas clave | Notas |
|---|---|---|
| `tenants` | id, slug (único), legal_name, ruc, entity_type, time_zone_id, logo_file_id, dpo_user_id, status, plan, subscription_start, subscription_end | Sin `tenant_id` (es la raíz). Acceso solo por `PlatformOperator` |
| `tenant_settings` | tenant_id (PK), arco_days, arco_day_kind (business/calendar), breach_notify_days, warn_days, session_timeout_min, lockout_attempts, lockout_minutes, max_upload_mb, compliance_weights (jsonb), weekly_digest_cron | Valores por defecto del SPEC §2.5 |
| `holidays` | tenant_id, date, name | Para plazos hábiles |
| `sequences` | tenant_id, scope, year, next_value | Únicos por (tenant_id, scope, year) |

### identity
| Tabla | Columnas clave | Notas |
|---|---|---|
| `users` | id, tenant_id, email (citext), full_name, position, org_unit_id, status (invited/active/locked/disabled), password_hash, security_stamp, totp_secret_enc, two_factor_enabled, lockout_end, failed_count, last_login_at, last_login_ip | ASP.NET Identity mapeado; único (tenant_id, email) |
| `recovery_codes` | user_id, code_hash, used_at | 10 por usuario |
| `roles` | id, tenant_id, name, is_system, requires_2fa | 6 de sistema por entidad + propios |
| `role_permissions` | role_id, module, can_view, can_edit, can_approve, can_export | PK (role_id, module) |
| `user_roles` | user_id, role_id, scope_all (bool) | |
| `user_role_units` | user_id, role_id, org_unit_id | Alcance por unidad (incluye descendientes vía `ltree`) |
| `sessions` | id, user_id, created_at, last_seen_at, ip, user_agent, revoked_at | Revocación en servidor |
| `invitations` | id, tenant_id, email, roles (jsonb), token_hash, expires_at, accepted_at | |

### audit-trail
| Tabla | Columnas clave | Notas |
|---|---|---|
| `audit_entries` | id (bigint identity), tenant_id, occurred_at_utc, user_id, ip, user_agent, module, action, entity_type, entity_id, entity_code, diff (jsonb, enmascarado), trace_id, prev_hash, hash | **Solo inserción**: `REVOKE UPDATE, DELETE`; cadena de hash por entidad; particionado mensual cuando crezca. Índices: (tenant_id, occurred_at_utc DESC), (tenant_id, entity_type, entity_id) |

### org
| Tabla | Columnas clave | Notas |
|---|---|---|
| `org_units` | id, tenant_id, code, name, unit_type, parent_id, path (ltree), head_user_id, email, status | Único (tenant_id, code); índice GiST en path |
| `processes` | id, tenant_id, code, name, process_type, org_unit_id, owner_user_id, description | Único (tenant_id, code) |

### catalogs
| Tabla | Columnas clave | Notas |
|---|---|---|
| `catalog_items` | id, tenant_id, catalog (legal_basis, data_category, subject_category, asset_type, classification, threat, vulnerability, recipient_type), code, name, description, is_sensitive, sort_order, is_system | Una tabla para catálogos simples; sembrados al crear la entidad |
| `threat_vulnerability_links` | threat_id, vulnerability_id | Sugerencias en el asistente de riesgo |

### files
| Tabla | Columnas clave | Notas |
|---|---|---|
| `files` | id, tenant_id, doc_type (evidence/policy/procedure/minutes/contract/other), title, current_version_id, valid_until, owner_user_id | |
| `file_versions` | id, file_id, version_no, storage_key, original_name, content_type, size_bytes, sha256, encryption_key_id, evidence_date, uploaded_by, uploaded_at | Inmutable |
| `file_links` | file_id, entity_type, entity_id | Vincula evidencias a RAT, activo, riesgo, control, plan, acción, hallazgo, solicitud, brecha |

### ropa (RAT)
| Tabla | Columnas clave | Notas |
|---|---|---|
| `processing_activities` | id, tenant_id, code, org_unit_id, process_id, responsible_user_id, status (draft/in_review/approved/archived), current_version_id, approved_version_id, risk_level, dpia_required, next_review_date, is_incomplete | Cabecera estable |
| `activity_versions` | id, activity_id, version_no, status, name, entity_role (controller/joint/processor), purpose, legal_basis_id, legal_norm, subject_categories (uuid[]), data_categories (uuid[]), has_sensitive (calculado), has_minors, data_origin, recipients (jsonb), international_transfers (jsonb: país, garantía), retention_period, retention_criteria, security_measures_text, processors (jsonb), submitted_by/at, approved_by/at, review_comments | **Inmutable al aprobarse** (trigger lo impide). `has_sensitive` se recalcula desde catálogos |
| `activity_control_links` | activity_version_id, control_id | Medidas de seguridad |
| `activity_assets` | activity_id, asset_id | |
| `import_jobs` | id, tenant_id, kind (ropa/assets/org), file_version_id, status, mapping (jsonb), result (jsonb: filas, errores) | |
| `import_mapping_templates` | id, tenant_id, kind, name, mapping (jsonb) | «RAT Prefectura» |

### assets
| Tabla | Columnas clave | Notas |
|---|---|---|
| `assets` | id, tenant_id, code, name, asset_type_id, description, owner_unit_id, owner_user_id, custodian_unit_id, custodian_user_id, location, classification_id, has_personal_data, c, i, a (smallint 1–5), value (calculado), status | Check: c,i,a entre 1 y 5 |

### risk
| Tabla | Columnas clave | Notas |
|---|---|---|
| `risk_methodologies` | id, tenant_id, name, size (3/4/5), probability_scale (jsonb), impact_scale (jsonb), formula (product/table), score_table (jsonb), levels (jsonb: nombre, min, max, color), appetite_max, control_reduction (jsonb), is_current | Una vigente por entidad (índice único parcial) |
| `risks` | id, tenant_id, code, risk_type (institutional/technological/personal_data), title, scenario, threat_id, vulnerability_id, owner_user_id, methodology_id, inherent_p, inherent_i, inherent_score, inherent_level, residual_p, residual_i, residual_score, residual_level, residual_justification, decision (mitigate/transfer/avoid/accept), acceptance_justification, accepted_by, next_review_date, status | Guarda la metodología usada |
| `risk_assets`, `risk_activities`, `risk_controls` | risk_id + asset_id / activity_id / control_id | `risk_controls` guarda `expected_effect` |
| `activity_risk_assessments` | id, tenant_id, activity_id, activity_version_id, answers (jsonb), score, level, dpia_required, assessed_by, assessed_at | Cuestionario por actividad |
| `dpias` | id, tenant_id, code, activity_id, status, step1..step5 (jsonb), dpo_opinion, approved_by, approved_at, report_file_id | EIPD |
| `risk_snapshots` | tenant_id, month, inherent_matrix (jsonb), residual_matrix (jsonb) | Para tendencia |

### controls
| Tabla | Columnas clave | Notas |
|---|---|---|
| `control_frameworks` | id, tenant_id, code (iso27001_2022/egsi_v3/custom), name, version | |
| `controls` | id, tenant_id, framework_id, ref (p. ej. 8.5), theme (organizational/people/physical/technological), title, description, is_pdp_specific | Títulos y descripciones propias (no texto de la norma) |
| `control_mappings` | control_id, mapped_control_id | ISO ↔ EGSI |
| `soa_entries` | id, tenant_id, control_id (único por tenant), applies, justification, status (not_started/planned/partial/implemented/na), responsible_user_id, last_review_at | |
| `treatment_plans` | id, tenant_id, code, title, responsible_user_id, start_date, due_date, status, progress_mode (calculated/manual), progress, budget, closure_file_id, approved_by/at, closed_by/at | |
| `plan_risks`, `plan_controls` | plan_id + risk_id / control_id | |
| `plan_actions` | id, plan_id, title, responsible_user_id, due_date, status (pending/in_progress/done), effort_weight, done_at | |

### assurance
| Tabla | Columnas clave | Notas |
|---|---|---|
| `audits` | id, tenant_id, code, title, audit_type, scope (jsonb: unidades, actividades), criteria, lead_auditor_id, team (uuid[]), start_date, end_date, status, report_file_id | |
| `audit_checklist_items` | id, audit_id, question, criterion_ref, answer (yes/no/partial/na), notes, file_id | |
| `findings` | id, tenant_id, code, audit_id, finding_type (major_nc/minor_nc/observation/improvement), description, criterion, org_unit_id, root_cause, status (open/in_treatment/to_verify/closed_effective/reopened), verified_by, verified_at, verification_notes | |
| `corrective_actions` | id, finding_id, code, description, responsible_user_id, due_date, status, done_at | |

### rights
| Tabla | Columnas clave | Notas |
|---|---|---|
| `rights_requests` | id, tenant_id, code, right_type (access/rectification/erasure/objection/portability/restriction/automated_decision), subject_name_enc, subject_id_enc, subject_id_bidx, subject_id_masked, representative (jsonb cifrado), channel, received_at, due_at, paused_days, identity_verified, status, decision (granted/partial/denied), decision_reason, response_file_id, closed_at | `due_at` recalculado por servicio de plazos |
| `rights_request_activities` | request_id, activity_id | |
| `rights_request_tasks` | id, request_id, org_unit_id, assignee_user_id, title, due_at, status, file_id | |
| `rights_request_pauses` | id, request_id, paused_at, resumed_at, reason | Subsanación |

### breaches
| Tabla | Columnas clave | Notas |
|---|---|---|
| `breaches` | id, tenant_id, code, title, detected_at, notify_due_at, breach_type (confidentiality/integrity/availability), data_categories (uuid[]), affected_subjects_approx, subject_risk (low/medium/high), status (detected/contained/assessed/notified/closed), reported_by, lessons_learned | |
| `breach_activities`, `breach_assets` | breach_id + activity_id / asset_id | |
| `breach_containment_actions` | id, breach_id, description, responsible_user_id, done_at | |
| `breach_notifications` | id, breach_id, recipient (authority/subjects), draft_file_id, sent_at, channel, acknowledgement | |

### compliance, reporting, notifications, data-export
| Tabla | Columnas clave | Notas |
|---|---|---|
| `compliance_snapshots` | tenant_id, month, index_total, by_component (jsonb), by_unit (jsonb) | Tendencia del tablero |
| `generated_reports` | id, tenant_id, report_type, format, filters (jsonb), file_version_id, sha256, verification_code, generated_by, generated_at | Página de verificación |
| `outbox_messages` | id, tenant_id, kind, payload (jsonb), idempotency_key (único), status, attempts, next_attempt_at, sent_at, last_error | Correos y alertas |
| `alert_rules` | tenant_id, alert_kind, enabled, days_before, recipients (jsonb) | |
| `jobs` | id, tenant_id, kind (export/report/snapshot/import), status, progress, payload, result, requested_by, created_at, finished_at | Trabajos en segundo plano |
| `data_exports` | id, tenant_id, scope (full/module), module, formats (text[]), job_id, file_storage_key, size_bytes, sha256, download_token_hash, expires_at, downloaded_at | Enlace de 24 h |

## 4. Reglas de integridad en base de datos

- `CHECK` en escalas (CID 1–5, P/I dentro del tamaño de la metodología se valida en Application).
- Trigger `forbid_update_approved_version` en `activity_versions` (no se edita una versión aprobada).
- `REVOKE UPDATE, DELETE ON audit_entries, file_versions FROM evopdp_app`.
- Índice único parcial `risk_methodologies (tenant_id) WHERE is_current`.
- Índice único `soa_entries (tenant_id, control_id)`.
- RLS habilitada y forzada (`FORCE ROW LEVEL SECURITY`) en todas las tablas con `tenant_id`.

## 5. Semillas

- **Por entidad nueva:** roles de sistema con la matriz del manual, catálogos (bases legales, categorías, tipos de activo, clasificaciones, amenazas/vulnerabilidades), 93 controles ISO 27001:2022 + EGSI v3 con correspondencias, SoA vacía, metodología 5×5 «Institucional», parámetros por defecto.
- **Demo (`seed-demo`):** entidad «H. Gobierno Provincial de Tungurahua (demo)» con los datos ficticios del manual: 40 unidades, 42 actividades, 128 activos, 87 riesgos con las matrices del mapa de calor, planes, auditoría AUD-2027-01, solicitudes SOL-2026-0009 a 0014 y brecha BR-2026-001. Usuarios ficticios con dominio `ejemplo.gob.ec`.
