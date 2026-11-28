using Azure;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace MsFoundryAgent.Tests;

public sealed class ProgramTests
{
    private readonly AIAgent _agent = Mock.Of<AIAgent>(agent => agent.Name == "RemoteAnders");

    [Theory]
    [InlineData("verify")]
    [InlineData("VERIFY")]
    public async Task VerifyRetrievesWithoutCreatingOrRequiringModel(string mode)
    {
        using var output = new StringWriter();
        int reads = 0;
        AIAgent? result = await Program.InitializeAgentAsync(
            [mode], Configuration(model: null),
            (_, _, _, _) => throw new Xunit.Sdk.XunitException("Verification attempted a write."),
            (endpoint, name) =>
            {
                Assert.Equal("https://example.services.ai.azure.com/api/projects/demo", endpoint.AbsoluteUri);
                Assert.Equal("AndersAgent", name);
                reads++;
                return Task.FromResult(_agent);
            }, output);

        Assert.Null(result);
        Assert.Equal(1, reads);
        Assert.Contains("verification succeeded", output.ToString());
        Assert.Contains("Name: RemoteAnders", output.ToString());
        Assert.DoesNotContain("Model:", output.ToString());
    }

    [Theory]
    [InlineData(404)]
    [InlineData(403)]
    [InlineData(503)]
    public async Task VerificationFailurePropagatesWithoutCreatingOrReportingSuccess(int status)
    {
        using var output = new StringWriter();
        var failure = new RequestFailedException(status, "Retrieval failed.");
        var actual = await Assert.ThrowsAsync<RequestFailedException>(() =>
            Program.InitializeAgentAsync(
                ["verify"], Configuration(),
                (_, _, _, _) => throw new Xunit.Sdk.XunitException("Verification attempted a write."),
                (_, _) => Task.FromException<AIAgent>(failure), output));

        Assert.Same(failure, actual);
        Assert.DoesNotContain("succeeded", output.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://example.com")]
    [InlineData("https://<resource>.services.ai.azure.com/api/projects/<project>")]
    [InlineData("https://user:password@example.com")]
    [InlineData("https://example.com?token=secret")]
    public async Task InvalidEndpointFailsBeforeRemoteOperations(string? endpoint)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Program.InitializeAgentAsync(
                ["verify"], Configuration(endpoint: endpoint),
                (_, _, _, _) => throw new Xunit.Sdk.XunitException("Unexpected creation."),
                (_, _) => throw new Xunit.Sdk.XunitException("Unexpected retrieval."),
                TextWriter.Null));
    }

    [Theory]
    [InlineData("deploy", true)]
    [InlineData("DEPLOY", true)]
    [InlineData(null, false)]
    public async Task CreationModesPreserveSettingsAndReturnOnlyChatAgent(string? mode, bool deploy)
    {
        int writes = 0;
        AIAgent? result = await Program.InitializeAgentAsync(
            mode is null ? [] : [mode], Configuration(),
            (_, name, model, instructions) =>
            {
                Assert.Equal("AndersAgent", name);
                Assert.Equal("gpt-4.1", model);
                Assert.Equal("Custom instructions", instructions);
                writes++;
                return Task.FromResult(_agent);
            },
            (_, _) => throw new Xunit.Sdk.XunitException("Creation mode attempted retrieval."),
            TextWriter.Null);

        Assert.Equal(1, writes);
        if (deploy)
            Assert.Null(result);
        else
            Assert.Same(_agent, result);
    }

    [Theory]
    [InlineData("Foundry:AgentName")]
    [InlineData("Foundry:ModelDeployment")]
    public async Task BlankRequiredCreationSettingFailsBeforeRemoteOperations(string key)
    {
        IConfiguration config = Configuration();
        config[key] = " ";
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Program.InitializeAgentAsync(
                ["deploy"], config,
                (_, _, _, _) => throw new Xunit.Sdk.XunitException("Unexpected creation."),
                (_, _) => throw new Xunit.Sdk.XunitException("Unexpected retrieval."),
                TextWriter.Null));
    }

    private static IConfiguration Configuration(
        string? endpoint = "https://example.services.ai.azure.com/api/projects/demo",
        string? model = "gpt-4.1") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Foundry:ProjectEndpoint"] = endpoint,
            ["Foundry:ModelDeployment"] = model,
            ["Foundry:AgentInstructions"] = "Custom instructions"
        }).Build();
}
