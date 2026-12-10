# VibeCast Chapter 7 image workflows

This checkpoint accompanies Chapter 7 of *Generative AI for .NET Developers with Microsoft Foundry*. It includes private media intake, image analysis with editable alternative text, and promotional image generation. Use the accepted episode plan from Chapter 6 as input for generation.

## Run locally

Install the .NET 10 SDK and use the package versions in Directory.Packages.props. From the repository root:

```shell
dotnet restore VibeCast.sln
dotnet build VibeCast.sln --no-restore
dotnet run --project src/VibeCast.Web --launch-profile https
```

Before launching the web project, set Foundry:ProjectEndpoint, Foundry:ApiKey, Foundry:ChatModelDeployment, and Foundry:ImageModelDeployment through .NET user secrets or environment variables. Use the Azure OpenAI resource endpoint and the names of your actual deployments. The chat deployment must support image input and structured outputs together. The image deployment must support a 1536 x 1024 PNG. This checkpoint includes migrations and applies them at startup. Use a separate development database and blob directory when comparing it with a build-along copy.

For a clean build-along, start on [section-06-episode-media-start](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/section-06-episode-media-start). The chapter's image-only reference keeps its configuration focused on chat and image generation. The wider course completion branch also includes speech and document analysis.
