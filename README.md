# Chapter 13 · Monitoring and Tuning Generative AI Applications in .NET

Start with the [tested application](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-12-ai-testing). Use .NET 10 and the Aspire 13.6.5 bundle. If needed, run `dotnet dnx --yes aspire.cli@13.6.5 -- setup` first. Restore packages before working offline.

## Check behaviour locally

```powershell
dotnet restore VibeCast.sln
dotnet build VibeCast.sln -c Release --no-restore
dotnet test VibeCast.sln -c Release --no-build
```

The [chat client](src/VibeCast.Infrastructure/AI/ChatResilienceClient.cs) starts a linked timer before requesting a permit. The page budget includes retrieval. [Cancellation tests](tests/VibeCast.Application.Tests/ChatResilienceClientTests.cs) cover a waiting call, an active call and stream disposal. In the [trace test](tests/VibeCast.Application.Tests/GroundedGenerationTests.cs) the retrieval and chat operations have a common parent.

## Measure a burst without a model

```powershell
dotnet run --project tools/ChatTiming -c Release
```

[ChatTiming](tools/ChatTiming/Program.cs) calls the real limiter and client with a local provider that waits 200 ms. It ignores web configuration. Each burst has six requests. The first round warms up the process. Five measured rounds alternate the order of the three configurations. Compare two and four permits with four queue slots. Then look at the zero-queue case and check the number of completed calls before comparing times.

`queuedAtSample` is a snapshot after issuing the calls. `lastMs` measures the elapsed time from the start of a burst to its last successful response. `maxEntryMs` is the longest wait from calling the wrapper to entering the provider, including local overhead. Rejected requests never reach the provider. Timing varies by computer. The program neither contacts a model nor estimates billed tokens.

## Follow an article request

To inspect the dashboard, use the development settings and private source material described in Chapter 11. A real article request calls paid services. Keep the sign-in URL private.

```powershell
dotnet run --project VibeCast.AppHost --launch-profile https
```

Open **vibecast-web**, generate an article from an approved document and find `blog.generate` in **Traces**. Inspect `blog.retrieve`, `blog.passages` and the chat operation. Check the article against its source before treating a shorter duration as an improvement.

## Book checkpoints

Each chapter builds on the one above it. Use the branch name when you check out the source.

11. [Retrieval-Augmented Generation with Foundry IQ](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-11-grounded-generation)
12. [Unit and Integration Testing for Generative AI in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-12-ai-testing)
13. [Monitoring and Tuning Generative AI Applications in .NET](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-13-monitoring-tuning)
14. [Containerizing .NET Applications with Aspire](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-14-local-containers)
15. [Deploying .NET Applications to Azure Container Apps](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-15-azure-container-apps)
