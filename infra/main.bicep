@description('Azure region for resources.')
param location string = resourceGroup().location

@description('Name of the Azure AI Search service (globally unique).')
param searchServiceName string = 'search-${uniqueString(resourceGroup().id, deployment().name)}')

resource search 'Microsoft.Search/searchServices@2023-11-01' = {
  name: searchServiceName
  location: location
  sku: {
    name: 'basic'
  }
  properties: {
    replicaCount: 1
    partitionCount: 1
    hostingMode: 'default'
    semanticSearch: 'free'
    disableLocalAuth: false
  }
}

@description('HTTPS endpoint for the search service (set AZURE_SEARCH_ENDPOINT in .env).')
output searchEndpoint string = 'https://${search.name}.search.windows.net'

@description('Search service resource id (for RBAC role assignments).')
output searchResourceId string = search.id
