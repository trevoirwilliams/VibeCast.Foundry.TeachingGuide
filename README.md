# Analyzing Documents with Azure Content Understanding

This is the completed Chapter 9 example for *Generative AI for .NET Developers with Microsoft Foundry*. It extends the [Chapter 8 Speech checkpoint](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-08-speech-transcription). Start there to write the code yourself. Use this branch to run the completed feature or [compare the changes](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/compare/book-chapter-08-speech-transcription...book-chapter-09-document-understanding).

## Run the completed example

Use the .NET 10 SDK, the EF Core command-line tools, and the package versions in `Directory.Packages.props`. From the repository root, restore and build the solution.

```powershell
dotnet restore VibeCast.sln
dotnet build VibeCast.sln --no-restore
```

Keep the [Chapter 8 settings](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-08-speech-transcription#run-the-application) for chat, image generation, and Speech. Choose a Foundry resource that supports the [prebuilt document search analyzer](https://learn.microsoft.com/en-us/azure/ai-services/content-understanding/concepts/prebuilt-analyzers#prebuilt-documentsearch). Check the model roles and supported deployments on your resource before analyzing a file.

In Table 9.2, `prebuilt-analyzer-completion-mini` maps to `report-documents` (`gpt-5.2`) and `prebuilt-analyzer-embedding` maps to `report-embeddings` (`text-embedding-3-large`). These are example deployment names. Use the mappings your analyzer supports. The analyzer uses the resource’s [model mappings](https://learn.microsoft.com/en-us/azure/ai-services/content-understanding/concepts/models-deployments). The application uses `Foundry:ChatModelDeployment` separately to assess relevance against the accepted episode plan.

For local development, replace both placeholders with the resource endpoint and a key from that same resource. Keep credentials out of the repository.

```powershell
dotnet user-secrets set "ContentUnderstanding:Endpoint" "<resource-endpoint>" --project src/VibeCast.Web
dotnet user-secrets set "ContentUnderstanding:ApiKey" "<resource-key>" --project src/VibeCast.Web
```

Apply the included migrations to your development database and start VibeCast. If you are comparing two working copies, give each its own SQLite database and private media directory.

```powershell
dotnet ef database update --project src/VibeCast.Infrastructure --startup-project src/VibeCast.Web
dotnet run --project src/VibeCast.Web --launch-profile https
```

## Assess documents against an episode plan

Choose two short PDFs or UTF-8 text files you have permission to process. Pick one that answers a question in your plan and another that covers an unrelated topic. Each assessment can incur charges for both document analysis and chat.

1. Sign in and open any episode. If it needs a plan, select **Generate plan** on **AI Planner**, review the result, and select **Save accepted plan**. Reopen the episode and check for **Saved episode plan**.
2. On **Media**, select **Add media**. Check the episode name, choose a file, select **Validate and upload**, and then select **Return to the episode workspace**. Repeat for the second file.
3. Select **Assess relevance** for the unrelated file. A negative decision leaves the upload on **Media** and keeps it out of **Supporting sources** on **AI Planner**.
4. Assess the other file. For a positive decision, open **Supporting sources** and select **Open cited file**. Check each useful point against the original passage or table row. Compare any matched evidence requirements with the wording in your saved plan.
5. Reopen the episode. Use **Reassess relevance** on the same upload to review it again. A positive decision updates the existing entry. A valid negative decision removes the recommendation and retains the upload.

For example, the host in Figure 9.2 is preparing *Responsible AI in Production*. A control reference explains what a developer can log when an AI request fails. A studio checklist helps the crew prepare for the recording, but it cannot answer the host’s question. You can make the same comparison with your own episode and documents.

## Follow the implementation

The chapter shows selected excerpts. Use the complete files below for the surrounding code.

- [Configuration](src/VibeCast.Infrastructure/Options/ContentUnderstandingOptions.cs) and [service registration](src/VibeCast.Infrastructure/DependencyInjection.cs) connect the Content Understanding client and the application services.
- The [document analysis service](src/VibeCast.Infrastructure/AI/FoundryEpisodeResourceAnalysisService.cs) opens the selected upload, checks its size, reserves an [attempt](src/VibeCast.Infrastructure/AI/DocumentAnalysisQuota.cs), and calls `prebuilt-documentSearch`.
- The [relevance prompt](src/VibeCast.Application/Episodes/EpisodeResourceRelevancePrompt.cs) pairs the document with the accepted plan. The [validator](src/VibeCast.Application/Episodes/SupportingSourceAssessmentValidator.cs) checks the [structured response](src/VibeCast.Application/Episodes/SupportingSourceAssessment.cs). An editor still needs to verify the claims.
- [EpisodeSupportingSource](src/VibeCast.Domain/Episodes/EpisodeSupportingSource.cs) and [VibeCastDbContext](src/VibeCast.Infrastructure/Data/VibeCastDbContext.cs) store one current recommendation per upload. [EfEpisodeService](src/VibeCast.Infrastructure/Episodes/EfEpisodeService.cs) loads the sources when you reopen the episode.
- [EpisodeWorkspace.razor](src/VibeCast.Web/Components/Pages/EpisodeWorkspace.razor) contains the button, request handler, status messages, and cancellation logic. [EpisodeSupportingSourcesPanel.razor](src/VibeCast.Web/Components/Pages/EpisodeSupportingSourcesPanel.razor) displays the saved points and links back to the original upload.

## Understand the limits

VibeCast accepts up to 25 pages per PDF and 50,000 UTF-16 code units per UTF-8 text file for analysis. Each running application instance allows ten attempts per owner per UTC day. A request that fails after the reservation still uses an attempt.

The chat request includes up to 24,000 UTF-16 code units of assembled document context. If an important passage is missing from the assessment, compare the analyzer’s Markdown with `analyzedContent` in `AssessRelevanceAsync`. A passage near the end of a document may fall outside that limit.
