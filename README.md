# Chapter 12 · Unit and Integration Testing for Generative AI in .NET

Start at the [Chapter 11 checkpoint](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-11-grounded-generation). All automated tests run without an Azure subscription. Restore the packages before working offline.

## Run a focused test

From the directory containing VibeCast.sln, use the .NET 10 SDK and PowerShell.

```powershell
dotnet test tests/VibeCast.Application.Tests --filter "FullyQualifiedName~InterruptedDraft"
dotnet test tests/VibeCast.Application.Tests --filter "FullyQualifiedName~PlanningWithToolServiceTests"
dotnet test tests/VibeCast.IntegrationTests --filter "FullyQualifiedName~EvidenceLink"
```

- [Planner](tests/VibeCast.Application.Tests/FoundryEpisodePlanningWithToolServiceTests.cs) supplies a 19-minute plan for a 20-minute episode. Change the last segment from five to six minutes on the second call. The real guidance function must run on both attempts. Its policy provider is read once.
- [Retrieval](tests/VibeCast.Application.Tests/GroundedGenerationTests.cs) uses the real Search SDK with a local HTTP handler. Withhold a document, send a foreign reference or return a 503. Check whether chat ran. For the interrupted draft cases the JSON is valid and only the completion reason changes.
- [Evidence link](tests/VibeCast.IntegrationTests/EvidenceEndpointTests.cs) uses the real ASP.NET Core endpoint, owner query and a temporary SQLite database. The test host substitutes authentication and storage. Its synthetic identity header has no meaning in the normal web application.
- [Capacity and cancellation](tests/VibeCast.Application.Tests/ChatResilienceClientTests.cs) holds a permit, cancels queued work and disposes an unfinished stream. The singleton limiter is local to the process. The 60-second chat timeout includes the wait for capacity. The page gives the generation operation two minutes and propagates cancellation to retrieval and chat. Cancellation is cooperative.

## Build and run the complete checkpoint

The AppHost uses Aspire 13.6.5. Install the [Aspire CLI and its local bundle](https://aspire.dev/get-started/install-cli/) before building the host. For the pinned version, run `dotnet dnx --yes aspire.cli@13.6.5 -- setup` with the .NET 10 SDK and let the download finish. If MSBuild reports [ASPIRE009](https://aspire.dev/diagnostics/aspire009/), check your CLI installation and the bundle location. The project pins the [patched YamlDotNet dependency](https://github.com/advisories/GHSA-r5w3-c3gf-w53h).

```powershell
dotnet restore VibeCast.sln
dotnet build VibeCast.sln -c Release --no-restore
dotnet test VibeCast.sln -c Release --no-build
```

To inspect a trace without calling a real model, run the test whose name starts with `DraftTrace`. It uses an ActivityListener, the chat instrumentation and a local response. Check the parent/child relationships and the synthetic text markers omitted from span attributes and events.

For an optional live demonstration, keep the [Chapter 11 configuration](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-11-grounded-generation#configure-the-exercise). Running retrieval and generation can incur Azure charges. Use synthetic files, a development login and a trusted local dashboard. Leave sensitive content capture off. Keep the dashboard sign-in URL private.

```powershell
dotnet run --project VibeCast.AppHost --launch-profile https
```

Open the web resource, sign in and generate a draft on **Knowledge sources**. Find `blog.generate` and its `blog.retrieve` child. Inspect the chat span and compare its interval with the parent. Nested times overlap. A successful HTTP response does not establish whether the article is supported.

For more practice, use separate checkouts of the [model behavior](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/blob/section-08-ai-behavior-tests-practice/docs/practice/README.md) and [chat resilience](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/blob/section-08-ai-engineering-practice/docs/practice/README.md) exercises. Both contain deliberately incomplete code.
