@{
    # Azure public cloud. Use a dedicated subscription and one existing AI resource group.
    # Copy to release.local.psd1 and replace all example inputs. No keys or passwords.
    Tenant        = '00000000-0000-0000-0000-000000000000'
    Subscription  = '00000000-0000-0000-0000-000000000000'
    Region        = 'eastus'
    Label         = 'demo42'
    OperatorIp    = '192.0.2.15'
    ServicesGroup = 'rg-your-ai-services'
    KnowledgeAccount = 'yourknowledgeaccount'
    KnowledgeContainer = 'vibecast-knowledge'
    SearchName    = 'your-search-service'
    KnowledgeBase = 'vibecast-kb'
    KnowledgeSource = 'vibecast-index-ks'
    SourcePathField = 'replace_with_verified_field'

    # Resource names for the role assignments can be the same or different.
    FoundryName = 'your-foundry'
    SpeechName = 'your-speech'
    ContentName = 'your-content'
    FoundryEndpoint = 'https://your-foundry.openai.azure.com/'
    SpeechEndpoint = 'https://your-speech.cognitiveservices.azure.com/'
    ContentEndpoint = 'https://your-content.services.ai.azure.com/'
    ChatDeployment = 'your-chat-deployment'
    ImageDeployment = 'your-image-deployment'
}
