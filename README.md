# Chapter 15 · Deploying .NET Applications to Azure Container Apps

Start with [Chapter 14](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-14-local-containers). This checkpoint keeps the local Aspire configuration and adds an explicit hosted path. You can complete all the checks below without creating Azure resources. The separate [release guide](docs/deploy-container-apps.md) covers permissions, deployment costs, application checks and rollback.

## Verify the checkout locally

Use PowerShell 7.2 or later, Git, the .NET 10 SDK, Docker with Linux containers, the [Aspire CLI](https://aspire.dev/get-started/install-cli/) and a [standalone Bicep CLI](https://learn.microsoft.com/azure/azure-resource-manager/bicep/install). Download packages and container images before working offline. The AppHost uses Aspire 13.6.5. If needed, install its matching bundle with `dotnet dnx --yes aspire.cli@13.6.5 -- setup`.

From the folder that contains the solution, run these checks.

```powershell
dotnet tool restore
dotnet restore VibeCast.sln
dotnet build VibeCast.sln -c Release --no-restore
dotnet test VibeCast.sln -c Release --no-build
./scripts/check-templates.ps1
./scripts/verify-local-database.ps1
./scripts/build-image.ps1
```

If Bicep is installed by the Azure CLI on Windows, use `./scripts/check-templates.ps1 -Bicep "$HOME/.azure/bin/bicep.exe"`. The scripts use PowerShell 7. The image build requires a clean Git checkout. It archives the committed source to an ignored directory under `artifacts`. No push is performed.

- [Hosted configuration tests](tests/VibeCast.IntegrationTests/HostedConfigurationTests.cs) reject a developer key, the wrong endpoint shape, a misplaced key ring, a versioned wrapping-key URL and password-based database access. They construct provider clients without calling the services.
- [Readiness tests](tests/VibeCast.IntegrationTests/ReadinessTests.cs) send HTTP probes through a test server. The process can be alive while a missing policy table, an expired policy or the absence of a default prevents a successful readiness response.
- [Database rehearsal](scripts/verify-local-database.ps1) runs a generated migration script twice against a disposable PostgreSQL instance with no published port. A fixture stands in for the two Entra catalog functions. The check rejects a conflicting object ID, preserves an administrator edit, permits account creation and denies schema, policy, role and migration-history changes. It leaves the SQL file in `artifacts/schema.sql` for review.
- [Template check](scripts/check-templates.ps1) compiles the linked parameter file with synthetic values. It checks identity attachment, probes, ingress, registration state, the image reference and the monitor setting. Neither the fixture nor the compiler verifies Azure authorization, network reachability or service availability.

## Run VibeCast locally

```powershell
$env:UseAzure = 'false'
dotnet run --project VibeCast.AppHost --launch-profile https
```

This uses the Chapter 14 database, Azurite volumes and development credentials. Follow the [local instructions](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-14-local-containers#check-a-replacement) for the upload and restart checks. Use synthetic data and keep the dashboard private. No local database or files move to Azure.

## Inspect the release path

The web application uses [AzureAccess](src/VibeCast.Infrastructure/Authentication/AzureAccess.cs) to select a managed identity for Production. The [Container App](infra/container-app.bicep) uses the same identity for registry access. Run the [release steps](docs/deploy-container-apps.md) only in a dedicated subscription with isolated data. The hosting group includes a NAT gateway, public IP address, a running replica, PostgreSQL and monitoring. They can cost money while idle.

## Book checkpoints

Each chapter builds on the one above it. Use the branch name when you check out the source.

11. [Retrieval-Augmented Generation with Foundry IQ](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-11-grounded-generation)
12. [Unit and Integration Testing for Generative AI in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-12-ai-testing)
13. [Monitoring and Tuning Generative AI Applications in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-13-monitoring-tuning)
14. [Containerizing .NET Applications with Aspire](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-14-local-containers)
15. [Deploying .NET Applications to Azure Container Apps](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-15-azure-container-apps)
