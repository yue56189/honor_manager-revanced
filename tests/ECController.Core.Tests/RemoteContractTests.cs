using System.Text.Json;
using System.Text.Json.Serialization;
using ECController.Core.Remote;

namespace ECController.Core.Tests;

public class RemoteContractTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public void RemoteCommand_roundtrips_as_json()
    {
        var command = new RemoteCommand
        {
            Type = RemoteCommandType.ApplyMode,
            Group = "性能模式",
            Mode = "Hunter1"
        };

        string json = JsonSerializer.Serialize(command, Options);
        RemoteCommand? loaded = JsonSerializer.Deserialize<RemoteCommand>(json, Options);

        Assert.NotNull(loaded);
        Assert.Equal(RemoteCommandType.ApplyMode, loaded.Type);
        Assert.Equal("性能模式", loaded.Group);
        Assert.Equal("Hunter1", loaded.Mode);
    }

    [Fact]
    public void RemoteResponse_and_status_roundtrip_as_json()
    {
        var response = new RemoteResponse
        {
            Success = true,
            Message = "ok",
            JsonPayload = "{\"a\":1}"
        };
        var status = new RemoteStatus
        {
            Connected = false,
            ServerAddress = "wss://example.com"
        };

        RemoteResponse? loadedResponse = JsonSerializer.Deserialize<RemoteResponse>(
            JsonSerializer.Serialize(response, Options),
            Options);
        RemoteStatus? loadedStatus = JsonSerializer.Deserialize<RemoteStatus>(
            JsonSerializer.Serialize(status, Options),
            Options);

        Assert.True(loadedResponse!.Success);
        Assert.Equal("ok", loadedResponse.Message);
        Assert.False(loadedStatus!.Connected);
        Assert.Equal("wss://example.com", loadedStatus.ServerAddress);
    }

    [Fact]
    public async Task NullRemoteTransport_returns_not_connected_failure()
    {
        IRemoteTransport transport = new NullRemoteTransport();

        RemoteStatus status = transport.GetStatus();
        RemoteResponse response = await transport.SendAsync(new RemoteCommand
        {
            Type = RemoteCommandType.GetStatus
        });

        Assert.False(transport.IsEnabled);
        Assert.False(status.Connected);
        Assert.False(response.Success);
    }
}
