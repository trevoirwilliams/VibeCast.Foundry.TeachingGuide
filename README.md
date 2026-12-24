# Chapter 10 · Preparing and Indexing Knowledge Sources

This branch builds on [Chapter 9](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-09-document-understanding). The application keeps the original upload in private storage. A signed-in owner can make a separate copy of an approved document available for indexing. The knowledge source page reads approval from SQLite. Use Search explorer to check what the indexer has processed.

## Run the local tests

Use the .NET 10 SDK selected by `global.json` and the packages pinned in `Directory.Packages.props`. From the directory containing `VibeCast.sln`, run the following commands.

```powershell
dotnet tool restore
dotnet restore VibeCast.sln
dotnet build VibeCast.sln -c Release --no-restore
dotnet test VibeCast.sln -c Release --no-build
```

[KnowledgeSourceTests](tests/VibeCast.Application.Tests/KnowledgeSourceTests.cs) uses SQLite in memory and a storage double. The tests cover selection, withdrawal, an unrelated owner, an unsupported upload, a failed copy, a database write failure and a failed cleanup. These checks need no Azure subscription.

## Run the application

Keep the [Chapter 9 settings](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-09-document-understanding#run-the-completed-example) for chat, images, Speech and Content Understanding. Use the Azure CLI to sign in to the subscription you intend to use. Set the Blob service endpoint and private container name on the web project. Replace the example account name with your own. Keep keys and tokens out of source control.

```powershell
az login
az account show --query "{name:name,id:id,user:user.name}" --output table
dotnet user-secrets set "KnowledgeStorage:ServiceUri" "https://youraccount.blob.core.windows.net/" --project src/VibeCast.Web
dotnet user-secrets set "KnowledgeStorage:ContainerName" "vibecast-knowledge" --project src/VibeCast.Web
dotnet run --project src/VibeCast.Web --launch-profile https
```

The application applies the supplied SQLite migration at startup. Give separate working copies separate development databases. The Azure identity used by [DefaultAzureCredential](src/VibeCast.Infrastructure/DependencyInjection.cs) needs blob read, write and delete access to the container. Check which credential was selected if a command works in Azure CLI but the application returns an authorization error.

1. Sign in to the local development site. Upload a short, approved TXT file using **Upload media**. Give it a distinctive sentence you can look up.
2. On **Media library**, use **All media** and select **Use as knowledge source**. Look for the document on **Knowledge sources** and find the copy under `owners/{ownerKey}/sources/{assetId:N}.txt` in the private container.
3. Clear the checkbox. Verify that the copy disappears and the original still opens. Approve it again before indexing.
4. Follow the [blob knowledge source instructions](https://learn.microsoft.com/azure/search/agentic-knowledge-source-how-to-blob) to connect the container to Foundry IQ. Use a dedicated service and nonconfidential examples. Storage, search, enrichment and embedding can incur charges.
5. Inspect the indexer result, query the generated index for the distinctive sentence and identify the filterable, retrievable string field containing the complete source URI. Save its exact name for Chapter 11. Keep the service only while you need it.

[EfMediaAssetService](src/VibeCast.Infrastructure/Media/EfMediaAssetService.cs) saves withdrawal before requesting deletion. Check storage if cleanup fails and check the index separately for stale passages. The sample does not implement a durable cleanup queue, a distributed transaction or instantaneous revocation of an in-flight request. See [deletion detection](https://learn.microsoft.com/azure/search/search-how-to-index-azure-blob-changed-deleted).
