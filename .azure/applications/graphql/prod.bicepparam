using './main.bicep'

param environment = 'prod'
param location = 'norwayeast'
param whitelistedIPs = [
  '51.120.88.54'
]
param imageTag = readEnvironmentVariable('IMAGE_TAG')
param revisionSuffix = readEnvironmentVariable('REVISION_SUFFIX')
// 4 rather than 2 while synchronous Redis calls block thread pool workers (see DOTNET_ThreadPool_ForceMinWorkerThreads in main.bicep)
param minReplicas = 4

param resources = {
    cpu: 2
    memory: '4Gi'
}

param otelTraceSamplerRatio = '0.05'

// Use dedicated workload profile
param workloadProfileName = 'Dedicated-D8'

// secrets
param environmentKeyVaultName = readEnvironmentVariable('AZURE_ENVIRONMENT_KEY_VAULT_NAME')
param containerAppEnvironmentName = readEnvironmentVariable('AZURE_CONTAINER_APP_ENVIRONMENT_NAME')
param appInsightConnectionString = readEnvironmentVariable('AZURE_APP_INSIGHTS_CONNECTION_STRING')
param appConfigurationName = readEnvironmentVariable('AZURE_APP_CONFIGURATION_NAME')
