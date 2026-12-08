using './main.bicep'

param location = readEnvironmentVariable('VIBECAST_AZURE_LOCATION')

param productionResourceGroupName = readEnvironmentVariable('VIBECAST_PRODUCTION_RESOURCE_GROUP')

param existingStorageSubscriptionId = readEnvironmentVariable('VIBECAST_STORAGE_SUBSCRIPTION_ID')

param existingStorageResourceGroupName = readEnvironmentVariable('VIBECAST_STORAGE_RESOURCE_GROUP')

param existingStorageAccountName = readEnvironmentVariable('VIBECAST_STORAGE_ACCOUNT_NAME')
