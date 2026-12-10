# VibeCast — Chapter 8 speech and document workflows

**Branch:** `book-chapter-08-speech-document-workflows`  
**Checkpoint:** Finished Chapter 8 book reference

Continue from your Chapter 7 working copy or use `book-chapter-07-image-workflows` to begin the Chapter 8 activities. For scaffolded speech and document exercises, consult `PRACTICE.md` and the setup instructions on `section-06-episode-media-practice`. Use this Chapter 8 reference to compare your finished implementation. The `main` branch is the navigation index.

## Chapter 8 configuration

In Content Understanding, map the `prebuilt-analyzer-completion-mini` alias used by `prebuilt-documentSearch` to a deployment of `gpt-5.2`. Verify the analyzer's supported models on the target resource using the 2025-11-01 API before submitting a document. Configure `text-embedding-3-large` for the embedding alias where the selected analyzer configuration requires it. Set `Foundry:ChatModelDeployment` to the structured-output-capable chat deployment already used by your application. This is a separate application setting from the analyzer alias. The relevance assessment starts with the completed example's 10,500 output-token cap.

The local sample checks the document before reserving a cloud analysis attempt. It accepts PDF files up to 25 pages and UTF-8 text up to 50,000 UTF-16 code units. Each owner can submit 10 attempts per UTC day per running application instance. A submitted attempt counts even when the service fails. The in-memory count resets on process restart. The existing 24,000-character extracted-context cap still applies to the separate chat request.

Analyze artwork, generate validated promotional images, transcribe recordings and assess supporting documents for an episode.

## What this checkpoint contains

The structured planner, domain validation, bounded repair, editorial-policy tool and accepted-plan persistence from Section 5 are present.

Artwork analysis, image generation, speech transcription and Content Understanding relevance assessment are implemented behind application contracts, with media persistence and validation.

## Lesson and code map

| Current Udemy lesson | Relevant code in this checkpoint | Engineering objective |
|---|---|---|
| Implement Foundry Image Understanding Model Call | [src/VibeCast.Infrastructure/AI/FoundryArtworkAnalysisService.cs](src/VibeCast.Infrastructure/AI/FoundryArtworkAnalysisService.cs) | Combine image content and episode context; return typed analysis. |
| Generate and Validate Promotional Artwork | [src/VibeCast.Infrastructure/AI/FoundryEpisodeArtworkGenerationService.cs](src/VibeCast.Infrastructure/AI/FoundryEpisodeArtworkGenerationService.cs) | Generate artwork and validate it before storage. |
| Transcribe and Attach an Episode Recording | [src/VibeCast.Infrastructure/AI/FoundryEpisodeTranscriptionService.cs](src/VibeCast.Infrastructure/AI/FoundryEpisodeTranscriptionService.cs) | Transcribe owned episode audio and persist the result. |
| Add Content Understanding Configurations and Services | [src/VibeCast.Infrastructure/AI/FoundryEpisodeResourceAnalysisService.cs](src/VibeCast.Infrastructure/AI/FoundryEpisodeResourceAnalysisService.cs) | Extract document content and assess relevance to the accepted plan. |

The map follows the live Udemy lesson titles and inspected code. Lecture numbers can change when practice articles are inserted. Exact spoken sequencing and timestamps have not been verified against the reattached transcript archive.

## Setup for this branch

Use **.NET 10 / C# 14** and the package versions checked into this branch. Review [Directory.Packages.props](Directory.Packages.props) before changing dependencies. Restore/build the checkpoint before diagnosing a cloud issue.

The web application uses SQLite and LocalBlobStorage for media in this checkpoint. Their configured paths can be relative to the process/content root; inspect the branch's appsettings and options rather than assuming every branch shares the same data directory. Save your work before changing checkpoints, and use a database appropriate to that branch's migrations.

Supply Foundry configuration to the web project using .NET user secrets or environment variables. `Foundry:ProjectEndpoint` is the repository's property name: its value is passed to AzureOpenAIClient, so use the endpoint expected by that client, not an arbitrary portal/project URL. The existing adapter uses `Foundry:ApiKey` and deployment names from the branch options.

```bash
dotnet dev-certs https --trust
dotnet restore VibeCast.sln
dotnet build VibeCast.sln --configuration Release --no-restore
dotnet run --project src/VibeCast.Web --launch-profile https
```

### Configuration reference

| Options file | Settings declared by this checkpoint |
|---|---|
| [src/VibeCast.Infrastructure/Options/BlobStorageOptions.cs](src/VibeCast.Infrastructure/Options/BlobStorageOptions.cs) | `RootPath`, `Capacity` |
| [src/VibeCast.Infrastructure/Options/ContentUnderstandingOptions.cs](src/VibeCast.Infrastructure/Options/ContentUnderstandingOptions.cs) | `Endpoint`, `ApiKey` |
| [src/VibeCast.Infrastructure/Options/FoundryOptions.cs](src/VibeCast.Infrastructure/Options/FoundryOptions.cs) | `ProjectEndpoint`, `ChatModelDeployment`, `ImageModelDeployment`, `ApiKey`, `MaxRetries` |
| [src/VibeCast.Infrastructure/Options/SpeechOptions.cs](src/VibeCast.Infrastructure/Options/SpeechOptions.cs) | `Endpoint`, `ApiKey` |

Use the matching configuration section names declared in these files. Environment variables use double underscores instead of colons. Keep credentials outside committed files. Startup validation may require settings for registered services even if your current task calls only one of them.

The local teaching account is defined in [SeedData.cs](src/VibeCast.Infrastructure/Data/SeedData.cs). Use it only in the local Development environment. [Program.cs](src/VibeCast.Web/Program.cs) and [DependencyInjection.cs](src/VibeCast.Infrastructure/DependencyInjection.cs) are authoritative for startup and registered services.

## Verify the learning objective

```bash
dotnet test VibeCast.sln --configuration Release --no-build
```

Use existing tests as regression checks, then perform the relevant feature smoke check below. “Complete” identifies a teaching reference; this documentation update does not certify a fresh build, passing test run or deployed environment.

Check an owned image, a generated PNG, a short audio clip and a relevant/irrelevant document. Confirm invalid or foreign-owned assets do not become accepted episode content.

## Checkpoint boundaries

- Navigation pages are not a feature checklist. Workflow, approval, evaluation or observability screens can remain presentation scaffolds; inspect their service calls before treating them as implemented capabilities.
- The channel queue is local and non-durable. Its presence does not provide a hosted message broker or durable execution.
- The recorded image-generation integration uses IImageGenerator with MEAI001 suppressed. Keep the checkpoint's dependency set when following the video; treat API migration as separate work.

## Related checkpoints

- [section-06-episode-media-complete](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/section-06-episode-media-complete) — this branch
- [section-06-episode-media-complete-ui](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/section-06-episode-media-complete-ui)
- [section-06-episode-media-practice](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/section-06-episode-media-practice)
- [section-06-episode-media-start](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/section-06-episode-media-start)
- [section-06-episode-media-start-ui](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/section-06-episode-media-start-ui)

Return to the [course branch index](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/main). The earlier generic branch-strategy/local-development documents may describe older snapshots; use this README and the linked source files for this branch's current setup.
