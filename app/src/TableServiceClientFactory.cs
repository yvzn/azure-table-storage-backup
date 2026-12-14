using Azure.Data.Tables;
using Azure.Identity;

namespace backup;

internal static class TableServiceClientFactory
{
	internal static TableServiceClient Create(string account, Func<string, string?> getSetting)
	{
		var endpointSetting = $"BACKUP_{account}_TABLE_ENDPOINT";
		var connectionStringSetting = $"BACKUP_{account}_CONNECTION_STRING";
		var endpoint = getSetting(endpointSetting);

		if (!string.IsNullOrWhiteSpace(endpoint))
		{
			if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
				throw new InvalidOperationException($"{endpointSetting} must be an absolute HTTPS URI.");

			return new TableServiceClient(uri, new DefaultAzureCredential());
		}

		var connectionString = getSetting(connectionStringSetting);
		if (string.IsNullOrWhiteSpace(connectionString))
			throw new InvalidOperationException($"Set {endpointSetting} or {connectionStringSetting}.");

		return new TableServiceClient(connectionString);
	}
}
