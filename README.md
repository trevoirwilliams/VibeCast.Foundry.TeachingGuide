# Chapter 11 · Retrieval-Augmented Generation with Foundry IQ

Start with the [Chapter 10 checkpoint](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-10-knowledge-sources). Keep its development settings and the approved documents in your own database and private storage. Use the same authenticated owner. The application reads the current approval for every selected asset before asking Foundry IQ for evidence.

## Check the local code

Use the .NET 10 SDK. Run these commands from the folder containing `VibeCast.sln`.

```powershell
dotnet tool restore
dotnet restore VibeCast.sln
dotnet build VibeCast.sln -c Release --no-restore
dotnet test VibeCast.sln -c Release --no-build
```

[GroundedGenerationTests](tests/VibeCast.Application.Tests/GroundedGenerationTests.cs) runs the Azure SDK against an in-memory HTTP handler. It checks the serialized intent, selected URLs, extraction budget, reference fields and handling of unusable evidence. No Azure subscription is needed for these tests.

## Configure the exercise

Use an isolated search service. Verify that the Blob knowledge source has indexed your files and that the semantic configuration prioritizes their text. Look for a filterable, retrievable string field containing the complete Blob URL for each passage. Compare the URL to the blob properties. Do not substitute the key of an individual chunk. The names and URI format below refer to the public Azure cloud.

Sign in to Azure CLI with the setup identity from Chapter 10. Inspect the [setup script](scripts/setup-vibecast-scoped-retrieval.ps1) before running it. Its two PUT requests create or replace the named search-index knowledge source and knowledge base. Use dedicated names. Keep the original Blob knowledge source, managed index, skillset and indexer. Search, embedding, model and storage charges can apply.

```powershell
az login
az account show --query "{name:name,id:id,user:user.name}" --output table
$service = Read-Host "Search service name"
$field = Read-Host "Exact Blob URI field"
$semantic = Read-Host "Semantic configuration name"
.\scripts\setup-vibecast-scoped-retrieval.ps1 `
    -SearchServiceName $service `
    -SourcePathField $field `
    -SemanticConfigurationName $semantic
```

The script expects `vibecast-blob-ks`, `vibecast-index-ks` and `vibecast-kb` unless you override their parameters. Check the sample values and destination before confirming. Run the four `dotnet user-secrets set` commands printed at the end. The application identity needs Search Index Data Reader for retrieval and access to the original media and approved copy for the storage features. The setup identity manages the definitions. Keep setup permissions separate from runtime access.

The sample pins Azure.Search.Documents 12.0.0 and the 2026-04-01 contract for minimal extractive retrieval. VibeCast submits one semantic intent and uses its own chat client for writing. See [Microsoft Learn on retrieval](https://learn.microsoft.com/azure/search/agentic-retrieval-how-to-retrieve) and [the API versions](https://learn.microsoft.com/azure/search/agentic-retrieval-how-to-migrate).

## Review a draft

Run `dotnet run --project src/VibeCast.Web --launch-profile https`. Sign in, open **Knowledge sources**, select **Use** for the control reference and enter a topic of 10 to 1,000 characters. Ask which information VCLOG17 permits you to record when a request fails. Select **Generate grounded blog**. Compare each cited passage to the original opened through the media endpoint. Repeat with only the studio schedule selected. A weak match may still pass a ranking threshold. The editor decides whether a claim is supported.

If no usable evidence appears, inspect the selected IDs, last indexer run, field name, exact path, semantic configuration and source data returned with references. Keep the filter in place. The page does not publish or persist a draft. Changing the prompt or the selected files clears the preview.

The independent [practice guide](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/blob/section-07-source-gallery-practice/docs/practice/README.md) covers filtering, reference parsing and validation. Its scaffold differs from this branch. Use a separate checkout for the exercises.
