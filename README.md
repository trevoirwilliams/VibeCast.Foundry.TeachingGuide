# Chapter 14 · Containerizing .NET Applications with Aspire

This branch starts at [Chapter 13](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-13-monitoring-tuning). The AppHost starts the web image, PostgreSQL and Azurite. It requires no Azure account. Do not expose this development setup to other users. It contains sample data and a known development login.

## Start with a clean shell

Use the .NET 10 SDK, PowerShell, a Linux container runtime and the [Aspire CLI](https://aspire.dev/get-started/install-cli/). From the solution directory, install the matching Aspire bundle if you haven't already. Use `dotnet dnx --yes aspire.cli@13.6.5 -- setup` and wait for completion. For [ASPIRE009](https://aspire.dev/diagnostics/aspire009/), check that MSBuild can find that bundle. Leave ports 8080 and 10000 through 10002 free.

```powershell
docker version
dotnet tool restore
dotnet restore VibeCast.sln
dotnet build VibeCast.sln -c Release --no-restore
dotnet test VibeCast.sln -c Release --no-build
$env:UseAzure = 'false'
dotnet run --project VibeCast.AppHost --launch-profile https
```

Use the HTTPS profile with a trusted ASP.NET Core development certificate. The AppHost starts the web container on http://localhost:8080. Use synthetic content only. Keep dashboard login links and credentials private.

If you have no development certificate, the following alternative is for an isolated development computer with **no live credentials**. Use a separate shell. The variables apply only to that process and its children. The first flag lets the .NET SDK run the AppHost directly. The second allows the local HTTP dashboard. Close that shell when you finish. Do not use these settings in a shared environment.

```powershell
$env:ASPIRE_SUPPRESS_CLI_RUN_HOOK = 'true'
$env:ASPIRE_ALLOW_UNSECURED_TRANSPORT = 'true'
$env:UseAzure = 'false'
dotnet run --project VibeCast.AppHost --launch-profile http
```

## Check a replacement

1. Wait for the web resource to become healthy. Visit http://localhost:8080/health and then http://localhost:8080. Register a test user with a unique email and a disposable password. On `/episodes/create` fill in a title, audience and objective. Save the episode and copy the workspace address.
2. In the episode workspace, open **Media**, choose **Add media** and upload the searchable PDF `dotnet-gc.pdf` from Chapter 11. Check the episode ID and use **Validate and upload**. Leave **Use as knowledge source** clear. Open the file from the gallery and copy its link. The original bytes should download as an attachment.
3. Try that link in a private window. Expect a sign-in challenge. Sign in as another test user and try the link again. Expect 404. Try uploading plain text renamed to end in .pdf. The rejected file should leave neither a validated media record nor a stored PDF.
4. In [Storage Explorer](https://learn.microsoft.com/azure/storage/common/storage-explorer-emulators) check the local HTTP emulator ports 10000 (blob), 10001 (queue) and 10002 (table). Look for `owners/<owner-key>/media/<id>.pdf` in `vibecast-media` and `keys.xml` in `vibecast-data-protection`. Do not print the keys.
5. Note the web container ID with `docker ps`. Stop the AppHost with Ctrl+C. Start the same profile from the same directory. Retain the two volumes and the AppHost secrets. Verify that the web container ID changed. In the original browser session, open the saved URLs again. An unexpired authentication ticket should still work. Compare the document contents.

Search and the model are unavailable in this configuration. Do not select generation, transcription, analysis or knowledge upload commands in this mode. Requests use reserved .invalid endpoints. The background worker uses an in-process queue. Replacing a container can interrupt work.

## Inspect the schema

The [PostgreSQL migration](src/VibeCast.Infrastructure/Data/PostgresMigrations) is already included. Start with an empty database. Development applies the migration at startup. The [archived SQLite files](docs/sqlite-migrations) describe the old provider. They do not transfer data. The [old Compose example](docs/previous-compose.yml) is historical.

To check the model without opening a database, use the following commands in a temporary shell. The design-time factory reads the variable by its literal name.

```powershell
$env:ConnectionStrings__vibecast = 'Host=localhost;Database=vibecast;Username=postgres'
$infra = 'src/VibeCast.Infrastructure'
$web = 'src/VibeCast.Web'
dotnet ef migrations has-pending-model-changes --project $infra --startup-project $web
dotnet ef migrations script 0 InitialPostgreSql --project $infra --startup-project $web
Remove-Item Env:ConnectionStrings__vibecast
```

## Generate an episode concept

Use a trusted HTTPS dashboard and a dedicated development subscription. Calls to Azure can incur charges. The database, media and keys still use the local stores. Put the following keys in **Manage User Secrets** on **VibeCast.AppHost**. Use the endpoint and deployment names from previous chapters. Secrets are stored unencrypted on your development machine and may be visible to anyone who can inspect the container. Keep them out of Dockerfiles, build arguments, logs and source control.

| AppHost configuration key | Web container variable |
| --- | --- |
| `Parameters:foundry-project-endpoint` | `Foundry__ProjectEndpoint` |
| `Parameters:foundry-chat-model-deployment` | `Foundry__ChatModelDeployment` |
| `Parameters:foundry-image-model-deployment` | `Foundry__ImageModelDeployment` |
| `Parameters:foundry-api-key` | `Foundry__ApiKey` |
| `Parameters:speech-endpoint` | `Speech__Endpoint` |
| `Parameters:speech-api-key` | `Speech__ApiKey` |
| `Parameters:content-understanding-endpoint` | `ContentUnderstanding__Endpoint` |
| `Parameters:content-understanding-api-key` | `ContentUnderstanding__ApiKey` |
| `Parameters:knowledge-storage-service-uri` | `KnowledgeStorage__ServiceUri` |
| `Parameters:knowledge-container-name` | `KnowledgeStorage__ContainerName` |
| `Parameters:knowledge-search-endpoint` | `KnowledgeStorage__SearchEndpoint` |
| `Parameters:knowledge-base-name` | `KnowledgeStorage__KnowledgeBaseName` |
| `Parameters:knowledge-source-name` | `KnowledgeStorage__KnowledgeSourceName` |
| `Parameters:knowledge-source-path-field` | `KnowledgeStorage__SourcePathField` |
| `Parameters:azure-tenant-id` | `AZURE_TENANT_ID` |
| `Parameters:azure-client-id` | `AZURE_CLIENT_ID` |
| `Parameters:azure-client-secret` | `AZURE_CLIENT_SECRET` |

The knowledge container, source, base and source path field must agree with the values verified in Chapter 11. Use a dedicated [development service principal](https://learn.microsoft.com/dotnet/azure/sdk/authentication/local-development-service-principal) for the last three entries. For document approval grant Storage Blob Data Contributor on the existing knowledge container. For retrieval grant Search Index Data Reader at the narrowest scope allowing the knowledge base request. Running `az login` on the host doesn't sign the container in.

In a new shell set `$env:UseAzure = 'true'` and start the HTTPS profile. Generate an episode concept using sample data. Compare the result to the objective. The switch applies to the current shell. Keep the service principal scoped to the development resources. Chapter 15 uses a managed identity.

## Book checkpoints

Each chapter builds on the one above it. Use the branch name when you check out the source.

11. [Retrieval-Augmented Generation with Foundry IQ](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-11-grounded-generation)
12. [Unit and Integration Testing for Generative AI in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-12-ai-testing)
13. [Monitoring and Tuning Generative AI Applications in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-13-monitoring-tuning)
14. [Containerizing .NET Applications with Aspire](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-14-local-containers)
15. [Deploying .NET Applications to Azure Container Apps](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-15-azure-container-apps)
