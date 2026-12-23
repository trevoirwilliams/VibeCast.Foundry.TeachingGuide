# Analyzing Documents with Azure Content Understanding

This is the completed Chapter 9 example for *Generative AI for .NET Developers with Microsoft Foundry*. It extends the [Chapter 8 Speech checkpoint](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-08-speech-transcription). Start there to write the code yourself. Use this branch to run the completed feature or [compare the changes](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/compare/book-chapter-08-speech-transcription...book-chapter-09-document-understanding).

## Run the completed example

Use the .NET 10 SDK, the EF Core command-line tools, and the package versions in `Directory.Packages.props`. From the repository root, restore and build the solution.

```powershell
dotnet restore VibeCast.sln
dotnet build VibeCast.sln --no-restore
```

Keep the [Chapter 8 settings](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-08-speech-transcription#run-the-application) for chat, image generation, and Speech. Choose a Foundry resource that supports the [prebuilt document search analyzer](https://learn.microsoft.com/en-us/azure/ai-services/content-understanding/concepts/prebuilt-analyzers#prebuilt-documentsearch). Check the model roles and supported deployments on your resource before analyzing a file.

Table 9.2 shows one configuration for the three settings in Content Understanding.

| Setting | Model alias | Example model |
| --- | --- | --- |
| Chat completion | `prebuilt-analyzer-completion` | `gpt-5.2` |
| Chat completion (mini) | `prebuilt-analyzer-completion-mini` | `gpt-5-mini` |
| Embedding | `prebuilt-analyzer-embedding` | `text-embedding-3-large` |

Check `models` and `supportedModels` in the analyzer definition. Map each required alias to a compatible deployment on your resource. A deployment can serve both completion roles when the model is supported for both. The [resource defaults](https://learn.microsoft.com/en-us/azure/ai-services/content-understanding/concepts/models-deployments) control which deployments Content Understanding uses. VibeCast uses `Foundry:ChatModelDeployment` separately to assess relevance against the accepted plan.

For a direct comparison with the .NET client, select the `2025-11-01` API in [Content Understanding Studio](https://contentunderstanding.ai.azure.com/) and connect the same Foundry resource. The new Foundry playground uses `2026-06-01-preview`. See [Microsoft’s comparison of the two interfaces](https://learn.microsoft.com/en-us/azure/ai-services/content-understanding/foundry-vs-content-understanding-studio).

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

1. Sign in and open any episode. If it needs a plan, select **Generate plan** on **AI Planner**, review the result, and select **Save accepted plan**. Reopen the episode to reload `episode.AcceptedPlan`, which enables the assessment button. Check for **Saved episode plan** on **AI Planner** and note the episode ID above the title.
2. On **Media**, select **Add media**. Check that the [upload page](src/VibeCast.Web/Components/Pages/MediaUpload.razor) shows the episode ID. If it says the file will go to the shared media library, return to the episode and start the upload there. Choose a file, select **Validate and upload**, and then select **Return to the episode workspace**. Repeat for the second file.
3. Select **Assess relevance** for the unrelated file. Read the message on **Media**. A valid negative decision leaves the upload attached and keeps it out of **Supporting sources** on **AI Planner**.
4. Assess the other file. For a positive decision, scroll to **Supporting sources** on **AI Planner** and select **Open cited file**. Check each useful point against the original passage or table row. Compare any matched evidence requirements with the wording in your saved plan.
5. Reopen the episode. Use **Reassess relevance** on the same upload to review it again. A positive decision updates the existing entry. A valid negative decision removes the recommendation and retains the upload.

## Inspect the two decisions in the debugger

For the example in Figures 9.2 and 9.3, the host of *Responsible AI in Production* wants to know what to log when an AI request fails. The studio checklist covers recording arrangements. The control reference provides guidance on logging. You can use any episode and documents that make a similar comparison.

To follow the request in [AnalyzeAsync](src/VibeCast.Infrastructure/AI/FoundryEpisodeResourceAnalysisService.cs), set these breakpoints before assessing the files.

- At the call to `AssessRelevanceAsync`, compare `analyzedContent` with the Markdown and any `Summary` field in `analysis.Contents[0]`. Look for the passage that answers the host’s question.
- At `if (!validation.IsValid)`, inspect `assessment.IsRelevant`, `assessment.Rationale`, `assessment.RelevantPoints`, and `assessment.MatchedEvidenceRequirements`. In Figure 9.2, the checklist receives a negative decision with a rationale and two empty arrays. The response passes validation, so `validation.IsValid` is `true` and the condition evaluates to `false`.
- Continue execution. In Figure 9.3, VibeCast lists the control reference after a positive decision. Open the original upload to verify the model’s suggestions. The link identifies the file, and the editor locates the supporting passage.

## Follow the implementation

The chapter shows selected excerpts. Use the complete files below for the surrounding code.

- [Configuration](src/VibeCast.Infrastructure/Options/ContentUnderstandingOptions.cs) and [service registration](src/VibeCast.Infrastructure/DependencyInjection.cs) connect the Content Understanding client and the application services.
- The [document analysis service](src/VibeCast.Infrastructure/AI/FoundryEpisodeResourceAnalysisService.cs) opens the selected upload, checks its size, reserves an [attempt](src/VibeCast.Infrastructure/AI/DocumentAnalysisQuota.cs), and calls `prebuilt-documentSearch`.
- The [relevance prompt](src/VibeCast.Application/Episodes/EpisodeResourceRelevancePrompt.cs) pairs the document with the accepted plan. The [validator](src/VibeCast.Application/Episodes/SupportingSourceAssessmentValidator.cs) checks the [structured response](src/VibeCast.Application/Episodes/SupportingSourceAssessment.cs). An editor still needs to verify the claims.
- [EpisodeSupportingSource](src/VibeCast.Domain/Episodes/EpisodeSupportingSource.cs) and [VibeCastDbContext](src/VibeCast.Infrastructure/Data/VibeCastDbContext.cs) store one current recommendation per upload. [EfEpisodeService](src/VibeCast.Infrastructure/Episodes/EfEpisodeService.cs) loads the sources when you reopen the episode.
- [EpisodeWorkspace.razor](src/VibeCast.Web/Components/Pages/EpisodeWorkspace.razor) contains the button, request handler, status messages, and cancellation logic. [EpisodeSupportingSourcesPanel.razor](src/VibeCast.Web/Components/Pages/EpisodeSupportingSourcesPanel.razor) displays the saved points and links back to the original upload.

## Understand the limits

VibeCast accepts up to 25 pages per PDF and 50,000 UTF-16 code units per UTF-8 text file for analysis. Each running application instance allows ten attempts per owner per UTC day. A request that fails after the reservation still uses an attempt.

`BuildSemanticContext` keeps the first 24,000 UTF-16 code units of the combined summary, Markdown, and labels. A passage near the end of a document can fall outside that limit. The separate `MaxOutputTokens` setting of `10_500` limits the chat model’s response. An interrupted response leaves the previous recommendation in place.
