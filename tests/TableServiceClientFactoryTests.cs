using backup;
using Xunit;

namespace backup.Tests;

public class TableServiceClientFactoryTests
{
	private const string SourceConnection = "UseDevelopmentStorage=true";
	private const string DestinationConnection = "DefaultEndpointsProtocol=https;AccountName=destination;AccountKey=YWJj;EndpointSuffix=core.windows.net";

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(true, true)]
	public void SelectsEachAccountIndependently(bool sourceEndpoint, bool destinationEndpoint)
	{
		var settings = new Dictionary<string, string?>
		{
			["BACKUP_SOURCE_CONNECTION_STRING"] = sourceEndpoint ? "invalid" : SourceConnection,
			["BACKUP_DESTINATION_CONNECTION_STRING"] = destinationEndpoint ? "invalid" : DestinationConnection,
			["BACKUP_SOURCE_TABLE_ENDPOINT"] = sourceEndpoint ? "https://source.table.core.windows.net" : null,
			["BACKUP_DESTINATION_TABLE_ENDPOINT"] = destinationEndpoint ? "https://destination-identity.table.core.windows.net" : ""
		};

		string? GetSetting(string name) => settings.GetValueOrDefault(name);

		var source = TableServiceClientFactory.Create("SOURCE", GetSetting);
		var destination = TableServiceClientFactory.Create("DESTINATION", GetSetting);

		Assert.Equal(sourceEndpoint ? "source.table.core.windows.net" : "127.0.0.1", source.Uri.Host);
		Assert.Equal(destinationEndpoint ? "destination-identity.table.core.windows.net" : "destination.table.core.windows.net", destination.Uri.Host);
		Assert.Equal(source.Uri.Host, source.GetTableClient("sample").Uri.Host);
		Assert.Equal(destination.Uri.Host, destination.GetTableClient("sample").Uri.Host);
	}

	[Fact]
	public void EndpointWorksWithoutConnectionString()
	{
		string? GetSetting(string name) => name == "BACKUP_SOURCE_TABLE_ENDPOINT"
			? "https://source.table.core.windows.net"
			: null;

		var client = TableServiceClientFactory.Create("SOURCE", GetSetting);

		Assert.Equal("source.table.core.windows.net", client.Uri.Host);
	}

	[Theory]
	[InlineData("not a uri")]
	[InlineData("http://source.table.core.windows.net")]
	public void InvalidEndpointDoesNotFallBackToConnectionString(string endpoint)
	{
		string? GetSetting(string name) => name.EndsWith("_TABLE_ENDPOINT") ? endpoint : SourceConnection;

		var error = Assert.Throws<InvalidOperationException>(() => TableServiceClientFactory.Create("SOURCE", GetSetting));

		Assert.Contains("BACKUP_SOURCE_TABLE_ENDPOINT", error.Message);
	}

	[Fact]
	public void MissingAccountConfigurationIdentifiesBothSettings()
	{
		var error = Assert.Throws<InvalidOperationException>(() => TableServiceClientFactory.Create("DESTINATION", _ => " "));

		Assert.Contains("BACKUP_DESTINATION_TABLE_ENDPOINT", error.Message);
		Assert.Contains("BACKUP_DESTINATION_CONNECTION_STRING", error.Message);
	}
}
