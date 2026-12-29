-- Run with psql in postgres as the designated Microsoft Entra administrator.
-- Supply runtime (managed identity name) and principal (its object ID).
BEGIN;
SELECT set_config('vibecast.role_name', :'runtime', true) AS runtime_name,
       set_config('vibecast.object_id', :'principal', true) AS principal_id
\gset
DO $mapping$
DECLARE
    runtime_name text := current_setting('vibecast.role_name');
    principal_id uuid := current_setting('vibecast.object_id')::uuid;
BEGIN
    IF current_database() <> 'postgres' OR
       runtime_name !~ '^id-vc-[a-z0-9]{13}$' THEN
        RAISE EXCEPTION 'Use postgres and the application identity name';
    END IF;

    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = runtime_name) THEN
        PERFORM pg_catalog.pgaadauth_create_principal_with_oid(
            runtime_name, principal_id::text, 'service', false, false);
    END IF;

    IF NOT EXISTS (
        SELECT FROM pg_catalog.pgaadauth_list_principals(false)
            AS p(role_name, kind, object_id, tenant_id, mfa, admin)
        WHERE p.role_name = runtime_name AND p.kind = 'service'
          AND p.object_id::uuid = principal_id AND p.admin = 0
    ) THEN
        RAISE EXCEPTION 'Stop. Role and managed identity do not match';
    END IF;
END
$mapping$;
COMMIT;
