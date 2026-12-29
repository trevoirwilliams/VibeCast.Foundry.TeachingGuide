using './main.bicep'

// Set these four variables in the PowerShell session that runs Azure CLI.
param label = readEnvironmentVariable('VIBECAST_LABEL')
param location = readEnvironmentVariable('VIBECAST_REGION')
param adminObjectId = readEnvironmentVariable('VIBECAST_ADMIN_ID')
param adminUpn = readEnvironmentVariable('VIBECAST_ADMIN_UPN')
