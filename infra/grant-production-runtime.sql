-- Use only in this new, dedicated database. Run as the migration owner.
BEGIN;
SELECT set_config('vibecast.role_name', :'runtime', true) AS runtime_name
\gset
DO $scope$
BEGIN
    IF current_database() <> 'vibecast' OR
       current_setting('vibecast.role_name') !~ '^id-vc-[a-z0-9]{13}$' THEN
        RAISE EXCEPTION 'Use vibecast and the application identity name';
    END IF;
END
$scope$;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT CONNECT ON DATABASE vibecast TO :"runtime";
GRANT USAGE ON SCHEMA public TO :"runtime";

-- Only the named application tables. New tables require a new review.
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
    public."Episodes", public."MediaAssets", public."ProcessingJobs",
    public."UserProfiles", public."EpisodeSupportingSources"
TO :"runtime";
GRANT SELECT, INSERT, UPDATE ON TABLE public."AspNetUsers"
TO :"runtime";
GRANT SELECT ON TABLE
    public."AspNetRoles", public."AspNetRoleClaims",
    public."AspNetUserClaims", public."AspNetUserLogins",
    public."AspNetUserRoles", public."AspNetUserTokens"
TO :"runtime";
REVOKE ALL ON TABLE public."EpisodeFormatPolicies" FROM :"runtime";
GRANT SELECT ON TABLE public."EpisodeFormatPolicies" TO :"runtime";
REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM :"runtime";

DO $verify$
DECLARE
    who text := current_setting('vibecast.role_name');
BEGIN
    IF has_schema_privilege(who, 'public', 'CREATE')
       OR has_table_privilege(who, 'public."__EFMigrationsHistory"',
            'SELECT,INSERT,UPDATE,DELETE')
       OR has_table_privilege(who, 'public."EpisodeFormatPolicies"',
            'INSERT,UPDATE,DELETE')
       OR NOT has_table_privilege(who, 'public."Episodes"', 'INSERT')
       OR NOT has_table_privilege(who, 'public."EpisodeFormatPolicies"',
            'SELECT') THEN
        RAISE EXCEPTION 'Review the effective runtime permissions';
    END IF;
END
$verify$;
COMMIT;
