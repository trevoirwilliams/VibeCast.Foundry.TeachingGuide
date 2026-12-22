# Analyzing Documents with Azure Content Understanding

This is the completed Chapter 9 example for *Generative AI for .NET Developers with Microsoft Foundry*. It extends the [Chapter 8 Speech checkpoint](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-08-speech-transcription). Start there to write the code yourself. Use this branch to run the completed feature or [compare the changes](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/compare/book-chapter-08-speech-transcription...book-chapter-09-document-understanding).

## Run the completed example

Use the .NET 10 SDK and the package versions in `Directory.Packages.props`. From the repository root, restore and build the solution.

```powershell
dotnet restore VibeCast.sln
dotnet build VibeCast.sln --no-restore
```

Keep the [Chapter 8 settings](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-08-speech-transcription#run-the-application) for chat, image generation, and Speech. Choose a Foundry resource that supports the [prebuilt document search analyzer](https://learn.microsoft.com/en-us/azure/ai-services/content-understanding/concepts/prebuilt-analyzers#prebuilt-documentsearch). Check the model roles and supported deployments on your resource before analyzing a file.

The chapter maps `prebuilt-analyzer-completion-mini` to a supported `gpt-5.2` deployment and uses `text-embedding-3-large` for the embedding role where required. The analyzer uses the resource’s [model mappings](https://learn.microsoft.com/en-us/azure/ai-services/content-understanding/concepts/models-deployments). The application uses `Foundry:ChatModelDeployment` separately to assess relevance against the accepted episode plan.

For local development, replace both placeholders with the resource endpoint and a key from that same resource. Keep credentials out of the repository.

```powershell
dotnet user-secrets set "ContentUnderstanding:Endpoint" "<resource-endpoint>" --project src/VibeCast.Web
dotnet user-secrets set "ContentUnderstanding:ApiKey" "<resource-key>" --project src/VibeCast.Web
dotnet run --project src/VibeCast.Web --launch-profile https
```

The app applies the included migrations on startup. You can continue with the database and private media directory from the published Chapter 8 checkpoint. If you created your own migrations while following the book, use a separate database and media directory for this completed example.

## Review a document

1. Sign in and open an episode with a saved, accepted plan. For the chapter example, ask which test set produced the assistant’s reported accuracy.
2. On **Media**, attach the evaluation report and a sponsor media kit. Use files you have permission to process. Each assessment can incur charges for document analysis and chat.
3. Select **Assess relevance** for the report. On **AI Planner**, find **Supporting sources** and choose **Open cited file**. Check the internal score of 94% and the public benchmark score of 81% against the original table.
4. Assess the sponsor kit against the same plan. If it provides no useful information for the episode, it should remain attached without appearing as a supporting source.
5. Reopen the episode and confirm the saved source is still listed. Reassessing the same upload updates its entry if it remains relevant. A valid negative decision removes the recommendation while retaining the original file.

## Follow the implementation

- [Document analysis service](src/VibeCast.Infrastructure/AI/FoundryEpisodeResourceAnalysisService.cs) opens the selected file, checks its size, calls `prebuilt-documentSearch`, and submits the result for a structured relevance assessment.
- [Assessment validator](src/VibeCast.Application/Episodes/SupportingSourceAssessmentValidator.cs) checks the response against the accepted plan. Review the source yourself before publishing a claim.
- [Episode workspace](src/VibeCast.Web/Components/Pages/EpisodeWorkspace.razor) starts the assessment. The [supporting sources panel](src/VibeCast.Web/Components/Pages/EpisodeSupportingSourcesPanel.razor) links each recommendation back to the original file.

The example accepts PDFs up to 25 pages and UTF-8 text up to 50,000 UTF-16 code units. It reserves up to ten attempts per owner per UTC day in the running application instance.

