# Transcribing Audio with Azure Speech

This is the completed example for Chapter 8 of *Generative AI for .NET Developers with Microsoft Foundry* and the starting point for Chapter 9. It builds on the private media library and artwork features from Chapter 7.

| Chapter | Start | Finish |
| --- | --- | --- |
| 8 · Transcribing audio | [Chapter 7](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-07-image-workflows) | This branch |
| 9 · Analyzing documents | This branch | [Chapter 9](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-08-speech-document-workflows) |

## Run the application

Use the .NET 10 SDK and run the commands from the directory containing `VibeCast.sln`. Keep your Chapter 7 settings for `Foundry:ProjectEndpoint`, `Foundry:ApiKey`, `Foundry:ChatModelDeployment`, and `Foundry:ImageModelDeployment`. For a fresh setup, see the [Chapter 7 configuration](https://github.com/trevoirwilliams/VibeCast.Foundry.TeachingGuide/tree/book-chapter-07-image-workflows#run-locally).

For local development, replace the placeholders with the endpoint and a key from the same resource in a region that supports fast transcription. Keep the key out of source control.

```powershell
dotnet user-secrets set "Speech:Endpoint" "<speech-endpoint>" --project src/VibeCast.Web
dotnet user-secrets set "Speech:ApiKey" "<speech-key>" --project src/VibeCast.Web
dotnet restore VibeCast.sln
dotnet build VibeCast.sln --no-restore
dotnet run --project src/VibeCast.Web --launch-profile https
```

The application applies the included migrations when it starts. If you are comparing this branch with a separate implementation, give each copy its own SQLite database and media directory. The migration for the transcript is already included here.

## Check the transcript

1. Sign in and open an episode whose language matches your recording.
2. Open **Transcript**, choose **Add recording**, and upload a short WAV file you have permission to process.
3. Return to the episode, select the recording, and play it before choosing **Transcribe recording**. This submits the audio to Azure Speech and can incur charges.
4. Reopen the episode and compare the saved transcript with the original audio. Check the source filename, locale, and transcription time.
5. Select another recording without transcribing it. The player should change while the saved transcript still identifies its original recording.

The [transcription service](src/VibeCast.Infrastructure/AI/FoundryEpisodeTranscriptionService.cs) checks the owner, episode attachment, media state, and audio type before sending the recording. The [episode workspace](src/VibeCast.Web/Components/Pages/EpisodeWorkspace.razor) lets the editor review the result alongside the recording.

