# Chapter 12 · Unit and Integration Testing for Generative AI in .NET

Start with [Chapter 11](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-11-grounded-generation). Use the .NET 10 SDK and run these commands from the directory containing `VibeCast.sln`. Restore requires the packages. The tests run without an Azure subscription, documents or a chat deployment.

```powershell
dotnet restore VibeCast.sln
dotnet build VibeCast.sln -c Release --no-restore
dotnet test VibeCast.sln -c Release --no-build
```

## Follow a decision through a test

- [Episode planning](tests/VibeCast.Application.Tests/FoundryEpisodePlanningWithToolServiceTests.cs) gives the planner 19 minutes of material for a 20-minute episode. The guidance function must run again on the repair attempt. Check how many times the policy provider was read.
- [Retrieval](tests/VibeCast.Application.Tests/GroundedGenerationTests.cs) sends the real SDK request to a local handler. Inspect the selected URI and the evidence identifier. The interrupted draft cases change the finish reason while keeping the JSON readable.
- [Cancellation](tests/VibeCast.Application.Tests/CancelledDraftTests.cs) starts with a valid selection and an already cancelled caller. Compare both call counters with a successful request.
- [Evidence access](tests/VibeCast.IntegrationTests/EvidenceEndpointTests.cs) checks the same link anonymously, as another user and as the owner. Only the last request may read the file. The test identity header is confined to the test host.

The audio buffer passage test in the text is a variation you can add yourself. Its name is `AudioBuffer_MapsPassageToSelectedAsset`.

```powershell
dotnet test tests/VibeCast.Application.Tests --filter "FullyQualifiedName~InterruptedDraft"
dotnet test tests/VibeCast.Application.Tests --filter "FullyQualifiedName~CancelledDraft"
dotnet test tests/VibeCast.IntegrationTests --filter "FullyQualifiedName~EvidenceLink"
```

## Book checkpoints

Each chapter builds on the one above it. Use the branch name when you check out the source.

11. [Retrieval-Augmented Generation with Foundry IQ](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-11-grounded-generation)
12. [Unit and Integration Testing for Generative AI in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-12-ai-testing)
13. [Monitoring and Tuning Generative AI Applications in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-13-monitoring-tuning)
14. [Containerizing .NET Applications with Aspire](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-14-local-containers)
15. [Deploying .NET Applications to Azure Container Apps](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-15-azure-container-apps)
