-- Only run inside the disposable, network-isolated PostgreSQL test.
DO $verify$
BEGIN
    IF (SELECT count(*) FROM public."__EFMigrationsHistory") <> 1
       OR (SELECT count(*) FROM public."EpisodeFormatPolicies") <> 1
       OR EXISTS (SELECT FROM public."AspNetUsers")
       OR EXISTS (SELECT FROM public."Episodes")
       OR NOT EXISTS (SELECT FROM public."EpisodeFormatPolicies"
                      WHERE "Rationale" = 'preserve administrator edit')
    THEN
        RAISE EXCEPTION 'Unexpected seed data or a destructive rerun';
    END IF;
END
$verify$;

BEGIN;
SET LOCAL ROLE :"runtime";
SELECT "Version" FROM public."EpisodeFormatPolicies";
INSERT INTO public."AspNetUsers" (
    "Id", "UserName", "EmailConfirmed", "PhoneNumberConfirmed",
    "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount",
    "DisplayName")
VALUES ('sample', 'editor', false, false, false, true, 0, 'Editor');
UPDATE public."AspNetUsers" SET "AccessFailedCount" = 1
WHERE "Id" = 'sample';
SELECT count(*) FROM public."AspNetUserClaims";
DO $denied$
BEGIN
    BEGIN
        PERFORM 1 FROM public."__EFMigrationsHistory";
        RAISE EXCEPTION 'Unexpected migration history access';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
    BEGIN
        UPDATE public."EpisodeFormatPolicies" SET "IsActive" = false;
        RAISE EXCEPTION 'Unexpected policy write';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
    BEGIN
        CREATE TABLE public.forbidden(id integer);
        RAISE EXCEPTION 'Unexpected schema write';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
    BEGIN
        PERFORM 1 FROM public.unrelated;
        RAISE EXCEPTION 'Unexpected access to an unrelated table';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
    BEGIN
        INSERT INTO public."AspNetRoles" ("Id") VALUES ('test');
        RAISE EXCEPTION 'Unexpected role creation';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
END
$denied$;
ROLLBACK;
