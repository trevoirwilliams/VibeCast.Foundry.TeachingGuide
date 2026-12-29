-- This private schema simulates two catalog calls only for the offline database check.
CREATE SCHEMA fixture;
CREATE TABLE fixture.map (
    name text, kind text, id text, tenant text, mfa integer, admin integer
);
CREATE FUNCTION fixture.pgaadauth_create_principal_with_oid(
    role_name text, object_id text, kind text, admin boolean, mfa boolean
) RETURNS text LANGUAGE plpgsql AS $create$
BEGIN
    EXECUTE format('CREATE ROLE %I NOLOGIN', role_name);
    INSERT INTO fixture.map VALUES
        (role_name, kind, object_id, 'local', mfa::int, admin::int);
    RETURN 'Created fixture role';
END
$create$;
CREATE FUNCTION fixture.pgaadauth_list_principals(boolean)
RETURNS SETOF fixture.map LANGUAGE sql AS
'SELECT * FROM fixture.map';
