using System.ClientModel;
using System.ClientModel.Primitives;
using System.Threading.RateLimiting;
using Azure;
using Azure.AI.ContentUnderstanding;
using Azure.AI.OpenAI;
using Azure.AI.Speech.Transcription;
using VibeCast.Infrastructure.Authentication;
using Azure.Search.Documents;
using Azure.Search.Documents.KnowledgeBases;
using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VibeCast.Application.Abstractions.Jobs;
using VibeCast.Application.Abstractions.Storage;
using VibeCast.Application.Episodes;
using VibeCast.Application.Knowledge;
using VibeCast.Application.Media;
using VibeCast.Application.Validation;
using VibeCast.Infrastructure.AI;
using VibeCast.Infrastructure.Data;
using VibeCast.Infrastructure.Episodes;
using VibeCast.Infrastructure.Jobs;
using VibeCast.Infrastructure.Media;
using VibeCast.Infrastructure.Options;
using VibeCast.Infrastructure.Storage;

namespace VibeCast.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddVibeCastInfrastructure(
        this IServiceCollection services, IConfiguration configuration,
        AzureAccess access)
    {
        var connectionString = configuration
            .GetConnectionString("vibecast");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Configure ConnectionStrings:vibecast.");
        }

        if (access.Hosted)
        {
            services.AddHostedDatabase(
                connectionString, access.Credential);
        }
        else
        {
            services.AddDbContextFactory<VibeCastDbContext>(options =>
                options.UseNpgsql(connectionString));
        }

        services.AddOptions<KnowledgeStorageOptions>()
            .Bind(configuration.GetSection(KnowledgeStorageOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(x => AzureAccess.IsResourceEndpoint(x.ServiceUri)
                    && AzureAccess.IsResourceEndpoint(x.SearchEndpoint),
                "Check the knowledge storage and search endpoints.")
            .ValidateOnStart();

        services.AddOptions<BackgroundJobsOptions>()
            .Bind(configuration.GetSection(BackgroundJobsOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<FoundryOptions>()
            .Bind(configuration.GetSection(FoundryOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(x => access.HasExpectedKey(x.ApiKey),
                "Check the Foundry credentials for this environment.")
            .Validate(x => AzureAccess.IsResourceEndpoint(
                    x.ProjectEndpoint),
                "Use the Azure OpenAI resource endpoint.")
            .ValidateOnStart();

        services.AddOptions<SpeechOptions>()
            .Bind(configuration.GetSection(SpeechOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(x => access.HasExpectedKey(x.ApiKey),
                "Check the Speech credentials.")
            .Validate(x => AzureAccess.IsResourceEndpoint(x.Endpoint),
                "Supply the Speech resource endpoint.")
            .ValidateOnStart();

        services.AddSingleton<IBlobStorage>(sp =>
            new AzureBlobStorage(
                sp.GetRequiredKeyedService<BlobContainerClient>(
                    "media"),
                sp.GetRequiredService<ILogger<AzureBlobStorage>>()));

        services.AddSingleton<BlobServiceClient>(serviceProvider =>
        {
            KnowledgeStorageOptions options = serviceProvider.GetRequiredService<IOptions<KnowledgeStorageOptions>>()
                    .Value;

            return new BlobServiceClient(
                new Uri(
                    options.ServiceUri,
                    UriKind.Absolute),
                access.Credential);
        });

        services.AddSingleton<BlobContainerClient>(serviceProvider =>
            {
                KnowledgeStorageOptions options = serviceProvider.GetRequiredService<IOptions<KnowledgeStorageOptions>>()
                        .Value;

                BlobServiceClient blobServiceClient = serviceProvider.GetRequiredService<BlobServiceClient>();

                return blobServiceClient.GetBlobContainerClient(options.ContainerName);
            });

        services.AddSingleton<KnowledgeBaseRetrievalClient>(
            serviceProvider =>
            {
                var options = serviceProvider
                    .GetRequiredService<IOptions<KnowledgeStorageOptions>>()
                    .Value;
                var clientOptions = new SearchClientOptions(
                    SearchClientOptions.ServiceVersion.V2026_04_01);

                return new KnowledgeBaseRetrievalClient(
                    new Uri(options.SearchEndpoint, UriKind.Absolute),
                    options.KnowledgeBaseName,
                    access.Credential,
                    clientOptions);
            });

        services.AddSingleton<IKnowledgeSourceStorage, AzureBlobKnowledgeSourceStorage>();

        services.AddSingleton<IBackgroundJobQueue, ChannelBackgroundJobQueue>();
        services.AddHostedService<BackgroundJobWorker>();

        services.AddSingleton<IValidator<CreateEpisodeRequest>, EpisodeDraftValidator>();
        services.AddSingleton<MediaUploadValidator>();
        services.AddSingleton<IValidator<MediaUploadRequest>>(sp =>
            sp.GetRequiredService<MediaUploadValidator>());
        services.AddSingleton<ArtworkAnalysisValidator>();
        services.AddSingleton<IValidator<ArtworkAnalysis>>(
            serviceProvider => serviceProvider.GetRequiredService<ArtworkAnalysisValidator>());

        services.AddSingleton<IValidator<EpisodePlan>, EpisodePlanValidator>();
        services.AddSingleton<IValidator<EpisodeFormatGuidanceValidationRequest>, EpisodeFormatGuidanceValidator>();

        services.AddScoped<IEpisodeService, EfEpisodeService>();
        services.AddScoped<IEpisodeFormatPolicyProvider, EfEpisodeFormatPolicyProvider>();
        services.AddScoped<IMediaAssetService, EfMediaAssetService>();

        services.AddSingleton<AzureOpenAIClient>(serviceProvider =>
        {
            FoundryOptions options = serviceProvider
                .GetRequiredService<IOptions<FoundryOptions>>()
                .Value;

            ILoggerFactory loggerFactory =
                serviceProvider
                    .GetRequiredService<ILoggerFactory>();

            AzureOpenAIClientOptions clientOptions = new()
            {
                RetryPolicy = new ClientRetryPolicy(
                    maxRetries: options.MaxRetries,
                    enableLogging: true,
                    loggerFactory: loggerFactory)
            };

            var endpoint = new Uri(options.ProjectEndpoint);
            return access.Hosted
                ? new AzureOpenAIClient(
                    endpoint, access.Credential, clientOptions)
                : new AzureOpenAIClient(
                    endpoint, new ApiKeyCredential(options.ApiKey!),
                    clientOptions);
        });

        services.AddSingleton<RateLimiter>(sp =>
        {
            var limits = sp.GetRequiredService<IOptions<FoundryOptions>>()
                .Value;
            return new ConcurrencyLimiter(new ConcurrencyLimiterOptions
            {
                PermitLimit = limits.MaxConcurrentChatRequests,
                QueueLimit = limits.ChatQueueLimit,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            });
        });

        services.AddSingleton<IChatClient>(serviceProvider =>
        {
            FoundryOptions options = serviceProvider
                .GetRequiredService<IOptions<FoundryOptions>>()
                .Value;

            AzureOpenAIClient azureOpenAIClient =
                serviceProvider.GetRequiredService<AzureOpenAIClient>();

            ILogger<ChatResponseLoggingClient> logger =
                serviceProvider.GetRequiredService<
                    ILogger<ChatResponseLoggingClient>>();

            ILoggerFactory loggerFactory =
               serviceProvider.GetRequiredService<
                   ILoggerFactory>();

            IChatClient providerClient = azureOpenAIClient
               .GetChatClient(options.ChatModelDeployment)
               .AsIChatClient();

            var bounded = new ChatResilienceClient(
                providerClient,
                TimeSpan.FromSeconds(options.ChatTimeoutSeconds),
                serviceProvider.GetRequiredService<RateLimiter>());

            var monitored = new ChatResponseLoggingClient(
                bounded, logger);

            return new ChatClientBuilder(monitored)
                .UseFunctionInvocation(loggerFactory, functions =>
                {
                    functions.MaximumIterationsPerRequest = 4;
                    functions.MaximumConsecutiveErrorsPerRequest = 0;
                    functions.AllowConcurrentInvocation = false;
                })
                .UseOpenTelemetry(
                    loggerFactory: loggerFactory,
                    sourceName: VibeCastAiTelemetry.SourceName,
                    configure: client =>
                    {
                        client.EnableSensitiveData = false;
                    })
                .Build(serviceProvider);
        });

        #pragma warning disable MEAI001
        services.AddSingleton<IImageGenerator>(serviceProvider =>
        {
            FoundryOptions options = serviceProvider
                .GetRequiredService<IOptions<FoundryOptions>>()
                .Value;

            AzureOpenAIClient azureOpenAIClient =
                serviceProvider
                    .GetRequiredService<AzureOpenAIClient>();

            return azureOpenAIClient
                .GetImageClient(options.ImageModelDeployment)
                .AsIImageGenerator();
        });
#pragma warning restore MEAI001

        services.AddSingleton<TranscriptionClient>(serviceProvider =>
        {
            SpeechOptions options = serviceProvider
                .GetRequiredService<IOptions<SpeechOptions>>()
                .Value;

            var endpoint = new Uri(options.Endpoint);
            return access.Hosted
                ? new TranscriptionClient(endpoint, access.Credential)
                : new TranscriptionClient(
                    endpoint, new ApiKeyCredential(options.ApiKey!));
        });

        services.AddOptions<ContentUnderstandingOptions>()
            .Bind(configuration.GetSection(
                ContentUnderstandingOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(x => access.HasExpectedKey(x.ApiKey),
                "Check the ContentUnderstanding credentials.")
            .Validate(x => AzureAccess.IsResourceEndpoint(x.Endpoint),
                "Supply the ContentUnderstanding resource endpoint.")
            .ValidateOnStart();

        services.AddSingleton<ContentUnderstandingClient>(sp =>
        {
            var options = sp
                .GetRequiredService<IOptions<ContentUnderstandingOptions>>()
                .Value;

            var endpoint = new Uri(options.Endpoint);
            return access.Hosted
                ? new ContentUnderstandingClient(
                    endpoint, access.Credential)
                : new ContentUnderstandingClient(
                    endpoint, new AzureKeyCredential(options.ApiKey!));
        });

        services.AddSingleton<DocumentAnalysisQuota>();
        services.AddSingleton<
            IValidator<SupportingSourceAssessmentValidationRequest>,
            SupportingSourceAssessmentValidator>();
        services.AddScoped<IEpisodeResourceAnalysisService,
            FoundryEpisodeResourceAnalysisService>();

        services.AddScoped<
            IEpisodeConceptGenerator,
            FoundryEpisodeConceptGenerator>();

        services.AddKeyedScoped<
            IEpisodePlanningService,
            FoundryEpisodePlanningService>(
            EpisodePlanningServiceKeys.WithoutTools);

        services.AddKeyedScoped<
            IEpisodePlanningService,
            FoundryEpisodePlanningWithToolService>(
            EpisodePlanningServiceKeys.WithTools);

        services.AddScoped<IArtworkAnalysisService, FoundryArtworkAnalysisService>();
        services.AddScoped<IEpisodeArtworkGenerationService, FoundryEpisodeArtworkGenerationService>();
        services.AddScoped<IEpisodeTranscriptionService, FoundryEpisodeTranscriptionService>();
        services.AddScoped<IGroundedBlogGenerationService,
            FoundryGroundedBlogGenerationService>();

        return services;
    }
}
