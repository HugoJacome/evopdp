using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EvoPdp.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Second multi-tenant barrier and immutable audit trail:
    /// role evopdp_app without BYPASSRLS, Row Level Security on every tenant table, cross-tenant login lookup
    /// through a SECURITY DEFINER function, append-only audit_entries with a per-tenant SHA-256 hash chain.
    /// </summary>
    public partial class SecurityAndRls : Migration
    {
        private static readonly string[] TenantTables =
        [
            "users", "tenant_settings", "roles", "user_roles", "user_role_units", "sessions",
            "recovery_codes", "audit_entries", "org_units", "processes", "catalog_items",
        ];

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DO $$ BEGIN
                  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'evopdp_app') THEN
                    CREATE ROLE evopdp_app NOLOGIN NOBYPASSRLS;
                  END IF;
                END $$;

                CREATE OR REPLACE FUNCTION app_current_tenant() RETURNS uuid
                LANGUAGE sql STABLE AS $$ SELECT NULLIF(current_setting('app.tenant_id', true), '')::uuid $$;

                GRANT USAGE ON SCHEMA public TO evopdp_app;
                GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA public TO evopdp_app;
                GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO evopdp_app;
                -- Physical deletes only on link tables managed by ASP.NET Identity and role assignments.
                GRANT DELETE ON user_tokens, user_claims, user_logins, user_roles, user_role_units TO evopdp_app;
                REVOKE ALL ON __ef_migrations_history FROM evopdp_app;
                GRANT SELECT ON __ef_migrations_history TO evopdp_app;
                -- Tenants are created by the platform operator (owner connection) only.
                REVOKE INSERT, UPDATE ON tenants FROM evopdp_app;
                -- Append-only trail (AC-AT-02).
                REVOKE UPDATE, DELETE, TRUNCATE ON audit_entries FROM evopdp_app;
                """);

            foreach (var table in TenantTables)
            {
                migrationBuilder.Sql(
                    $"""
                    ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;
                    CREATE POLICY tenant_isolation ON {table}
                      USING (tenant_id = app_current_tenant())
                      WITH CHECK (tenant_id = app_current_tenant());
                    """);
            }

            migrationBuilder.Sql(
                """
                ALTER TABLE tenants ENABLE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON tenants USING (id = app_current_tenant());

                ALTER TABLE role_permissions ENABLE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON role_permissions
                  USING (EXISTS (SELECT 1 FROM roles r WHERE r.id = role_id))
                  WITH CHECK (EXISTS (SELECT 1 FROM roles r WHERE r.id = role_id));

                ALTER TABLE user_tokens ENABLE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON user_tokens
                  USING (EXISTS (SELECT 1 FROM users u WHERE u.id = user_id))
                  WITH CHECK (EXISTS (SELECT 1 FROM users u WHERE u.id = user_id));
                ALTER TABLE user_claims ENABLE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON user_claims
                  USING (EXISTS (SELECT 1 FROM users u WHERE u.id = user_id))
                  WITH CHECK (EXISTS (SELECT 1 FROM users u WHERE u.id = user_id));
                ALTER TABLE user_logins ENABLE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON user_logins
                  USING (EXISTS (SELECT 1 FROM users u WHERE u.id = user_id))
                  WITH CHECK (EXISTS (SELECT 1 FROM users u WHERE u.id = user_id));

                -- Only cross-tenant read in the system: returns the tenant of an e-mail so login can set the context.
                CREATE OR REPLACE FUNCTION auth_tenant_for_email(p_normalized_email text) RETURNS uuid
                LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public AS $$
                  SELECT tenant_id FROM users WHERE normalized_email = p_normalized_email AND status <> 'disabled' LIMIT 1
                $$;
                REVOKE ALL ON FUNCTION auth_tenant_for_email(text) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION auth_tenant_for_email(text) TO evopdp_app;

                -- Hash chain of the audit trail, per tenant.
                CREATE OR REPLACE FUNCTION audit_canonical(e audit_entries) RETURNS text
                LANGUAGE sql IMMUTABLE AS $$
                  SELECT concat_ws('|', e.id, e.tenant_id,
                    to_char(e.occurred_at_utc AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS.US'),
                    e.user_id, e.ip, e.module, e.action, e.entity_type, e.entity_id, e.entity_code, e.diff::text, e.trace_id)
                $$;

                CREATE OR REPLACE FUNCTION audit_entries_chain() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE v_prev bytea;
                BEGIN
                  PERFORM pg_advisory_xact_lock(hashtextextended('audit:' || NEW.tenant_id::text, 0));
                  NEW.id := nextval(pg_get_serial_sequence('audit_entries', 'id'));
                  SELECT hash INTO v_prev FROM audit_entries WHERE tenant_id = NEW.tenant_id ORDER BY id DESC LIMIT 1;
                  NEW.prev_hash := v_prev;
                  NEW.hash := sha256(coalesce(v_prev, '\x'::bytea) || convert_to(audit_canonical(NEW), 'UTF8'));
                  RETURN NEW;
                END $$;

                CREATE TRIGGER trg_audit_entries_chain BEFORE INSERT ON audit_entries
                FOR EACH ROW EXECUTE FUNCTION audit_entries_chain();

                -- Verifier: walks the chain of the current tenant and returns the first broken row, if any.
                CREATE OR REPLACE FUNCTION audit_verify_chain() RETURNS TABLE(checked bigint, first_broken_id bigint)
                LANGUAGE plpgsql STABLE AS $$
                DECLARE r audit_entries; v_prev bytea := NULL; v_count bigint := 0;
                BEGIN
                  FOR r IN SELECT * FROM audit_entries WHERE tenant_id = app_current_tenant() ORDER BY id LOOP
                    v_count := v_count + 1;
                    IF r.prev_hash IS DISTINCT FROM v_prev
                       OR r.hash IS DISTINCT FROM sha256(coalesce(v_prev, '\x'::bytea) || convert_to(audit_canonical(r), 'UTF8')) THEN
                      checked := v_count; first_broken_id := r.id; RETURN NEXT; RETURN;
                    END IF;
                    v_prev := r.hash;
                  END LOOP;
                  checked := v_count; first_broken_id := NULL; RETURN NEXT;
                END $$;
                GRANT EXECUTE ON FUNCTION audit_verify_chain() TO evopdp_app;

                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE ON TABLES TO evopdp_app;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO evopdp_app;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS trg_audit_entries_chain ON audit_entries;
                DROP FUNCTION IF EXISTS audit_verify_chain();
                DROP FUNCTION IF EXISTS audit_entries_chain();
                DROP FUNCTION IF EXISTS audit_canonical(audit_entries);
                DROP FUNCTION IF EXISTS auth_tenant_for_email(text);
                """);
            foreach (var table in TenantTables.Concat(["tenants", "role_permissions", "user_tokens", "user_claims", "user_logins"]))
            {
                migrationBuilder.Sql($"DROP POLICY IF EXISTS tenant_isolation ON {table}; ALTER TABLE {table} DISABLE ROW LEVEL SECURITY;");
            }

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS app_current_tenant();");
        }
    }
}
