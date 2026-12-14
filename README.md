# azure-table-storage-backup

Automated Azure Table Storage Backup: run periodic backups of Azure Storage Tables to another Storage Account.

## Deploy in Azure

To deploy the function app to Azure, follow these steps:

1. Fork the repository to your GitHub account.
2. Create a Azure Function App in the Azure Portal (Use .NET 8 isolated runtime).
3. Create a pipeline in Azure DevOps using the provided `azure-pipelines.yml` file.
4. Add the necessary variables and environments required by the `azure-pipelines.yml` file to your Azure DevOps pipeline configuration:

Variables:

- `functionAppName`: The name of the Azure Function App you created in the Azure Portal.
- `azureSubscription`: The Azure subscription ID where the Function App will be deployed.

Environment:

- `Azure`: This environment should be configured in Azure DevOps to include the necessary service connections and permissions to deploy resources to your Azure subscription.

5. Add [required configurations / environment variables](#configuration) in Azure Function App
6. To schedule backups through Azure DevOps, create a separate pipeline from `azure-pipelines-backup.yml` and authorize it to use the `backup` variable group. Add `functionAppUrl` (the Function App base URL, for example `https://example.azurewebsites.net`) and `functionHostKey` (a secret host key) to that group. Do not configure schedules in the pipeline UI, because UI schedules override YAML schedules.

The backup pipeline invokes the daily endpoint at 01:00 UTC every day, the weekly endpoint at 11:00 UTC every Wednesday, and the monthly endpoint at 03:00 UTC on the first Sunday of each month. The monthly pipeline runs every Sunday but skips the invocation after the seventh day. Scheduled runs must be enabled for the `main` branch.

The existing timers remain active independently of this pipeline. To avoid duplicate backups, disable them using the Function App settings `AzureWebJobs.BackupTablesDaily.Disabled`, `AzureWebJobs.BackupTablesWeekly.Disabled`, and `AzureWebJobs.BackupTablesMonthly.Disabled`, each set to `true`. If the timers are retained, avoid overlapping timer and HTTP executions for the same frequency: both write to the same backup tables.

The endpoints wait for the backup routine to finish, but individual table failures are logged and do not change the HTTP success response, matching the timer functions' existing behavior. Azure's HTTP request timeout can also be reached for long backups while the function continues running; monitor function logs for the final outcome.

### HTTP backup endpoints

Send a POST request to `/api/BackupTablesDailyHttp`, `/api/BackupTablesWeeklyHttp`, or `/api/BackupTablesMonthlyHttp`. Each endpoint requires a function key or host key in the `x-functions-key` header and uses the same backup routine as its corresponding timer. For example:

```sh
curl -X POST -H "x-functions-key: $FUNCTION_HOST_KEY" \
  "$FUNCTION_APP_URL/api/BackupTablesDailyHttp"
```

## Run locally

### Tooling Required

To run this project locally, you will need the following:

- [.NET SDK](https://dotnet.microsoft.com/download)
- [Azure Functions Core Tools](https://docs.microsoft.com/en-us/azure/azure-functions/functions-run-local)
- [NodeJS](https://nodejs.org/en/download/package-manager/current) (for local Azure Storage emulation)

### Running a Test Database

Azurite runs a local Azure Storage emulator. By [creating 2 accounts in Azurite](https://learn.microsoft.com/en-us/azure/storage/common/storage-use-azurite?tabs=npm%2Cblob-storage#custom-storage-accounts-and-keys) (*devstoreaccount1* and *devstoreaccount2*), it can be used for both the backup source and the backup destination.

Navigate to the `db/` directory and run the following command based on your operating system:

#### Windows

```sh
npm install
npm run dev:windows
```

#### Linux

```sh
npm install
npm run dev:linux
```
This will start the Azurite emulator with the necessary configuration for local development.

### Configuration in local.settings.json

Copy the `local.settings.json.sample` file to `local.settings.json` in the `app/src/` directory and update the configuration as needed:

| <a name="configuration" id="configuration"></a> Setting | Value |
|---|---|
| BACKUP_SOURCE_CONNECTION_STRING | connection string to the backup source account, unless its table endpoint is set |
| BACKUP_SOURCE_TABLE_ENDPOINT | optional HTTPS table service endpoint for identity-based source access, e.g. `https://source.table.core.windows.net` |
| BACKUP_DESTINATION_CONNECTION_STRING | connection string to the backup destination account, unless its table endpoint is set |
| BACKUP_DESTINATION_TABLE_ENDPOINT | optional HTTPS table service endpoint for identity-based destination access, e.g. `https://destination.table.core.windows.net` |
| BACKUP_SOURCE_TABLES | comma separated list of tables to backup from source account |
| BACKUP_DAILY_SCHEDULE | [Cron expression](https://github.com/atifaziz/NCrontab) to define the periodicity of the backup |
| BACKUP_WEEKLY_SCHEDULE | [Cron expression](https://github.com/atifaziz/NCrontab) to define the periodicity of the weekly backup |
| BACKUP_MONTHLY_SCHEDULE | [Cron expression](https://github.com/atifaziz/NCrontab) to define the periodicity of the monthly backup |

The project backs up `BACKUP_SOURCE_TABLES` from the source account to the destination account. Configure each account independently: when its table endpoint is nonempty, it takes precedence over its connection string and uses `DefaultAzureCredential`; otherwise, its connection string is required. Either, both, or neither account can use identity-based access. Invalid endpoints fail rather than falling back to the connection string.

For managed identity, enable an identity on the Function App and assign it appropriate Azure Table Storage data-plane roles: **Storage Table Data Reader** on the source and **Storage Table Data Contributor** on the destination, scoped to the relevant accounts. The destination must allow listing, creating, and deleting tables and writing entities. Role assignments may take time to propagate. For a user-assigned managed identity, configure `AZURE_CLIENT_ID` with its client ID. `DefaultAzureCredential` also supports developer credentials such as Azure CLI sign-in when running locally. See [Azure Identity credential chains](https://learn.microsoft.com/en-us/dotnet/azure/sdk/authentication/credential-chains) for the credential order.

Existing connection-string configurations, including Azurite, continue to work without endpoint settings. These backup settings do not change the separate `AzureWebJobsStorage` setting used by the Functions host.

### Building and Running the Azure Function

Navigate to the `app/src/` directory and run the following commands to build and start the Azure Function:

```sh
dotnet build
func start
```

This will build the project and start the Azure Functions runtime.

The solution is `app/backup.sln`, and package versions are managed centrally in `app/Directory.Packages.props`. Open `app/` as the VS Code workspace to use the included tasks and debugging configuration. Run the tests from the repository root with `dotnet test app/backup.sln`.

### Invoking the Test Endpoint
Once the Azure Function is running, you can invoke the test endpoint using a tool like `curl` or Insomnia. Assuming the function is running in Debug on the default port (7071), you can use the following command:

```sh
curl -X POST http://localhost:7071/api/BackupTables
```

This will trigger the *BackupTablesTest* function and you should see the logs in the console indicating the function execution.

## Restoration Process

Restoration of the latest backup can be achieved by simply swapping the source and backup storage accounts in the client applications. This is the advantage of having a storage account as a backup medium.

By configuring the client applications to use the backup storage account as the source, you can easily restore the data to its original state or to a new storage account.

Restoration of weekly and monthly backups requires one more manual step: rename the tables to restore by removing the `weekly` and `monthly` prefixes.

## Licensing

This open source software is distributed under MIT license, please refer to [LICENSE](LICENSE) file.

(c) 2024 Yvan Razafindramanana

### Third party licenses

This project uses open-source, third party software:

- [.NET SDK](https://github.com/dotnet/sdk): MIT License, Copyright (c) .NET Foundation
- [Azure Function Core Tools](https://github.com/Azure/azure-functions-core-tools): MIT License, Copyright (c) .NET Foundation
- [Azurite](https://github.com/Azure/Azurite): MIT License, Copyright (c) Microsoft Corporation
