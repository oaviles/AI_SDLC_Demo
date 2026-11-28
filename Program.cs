using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.AzureAI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace MsFoundryAgent;

public static class Program
{
    private const string DefaultAgentName = "AndersAgent";
    private const string DefaultAgentInstructions =
        "You are an analytical AI agent specialized in reading, understanding, and extracting insights from provided information.";

    public static async Task Main(string[] args)
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false)
            .AddEnvironmentVariables()
            .Build();

        var credential = new DefaultAzureCredential();

        AIAgent? agent = await InitializeAgentAsync(
            args, config,
            async (endpoint, name, model, instructions) =>
                await new AIProjectClient(endpoint, credential).CreateAIAgentAsync(
                    name: name, model: model, instructions: instructions,
                    description: null, tools: []),
            async (endpoint, name) =>
                await new AIProjectClient(endpoint, credential).GetAIAgentAsync(name, tools: []),
            Console.Out);

        if (agent is null)
        {
            return;
        }

        Console.WriteLine("Agent created. Starting multi-turn conversation (type 'quit' to exit).\n");

        AgentSession session = await agent.CreateSessionAsync();

        while (true)
        {
            Console.Write("You: ");
            string? userInput = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(userInput) ||
                userInput.Equals("quit", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            Console.Write("Agent: ");
            await foreach (AgentResponseUpdate update in agent.RunStreamingAsync(
                new ChatMessage(ChatRole.User, userInput), session, null, default))
            {
                if (!string.IsNullOrEmpty(update.Text))
                {
                    Console.Write(update.Text);
                }
            }
            Console.WriteLine("\n");
        }

        Console.WriteLine("Session ended. Agent was not deleted.");
    }

    internal static async Task<AIAgent?> InitializeAgentAsync(
        string[] args,
        IConfiguration config,
        Func<Uri, string, string, string, Task<AIAgent>> createAgent,
        Func<Uri, string, Task<AIAgent>> getAgent,
        TextWriter output)
    {
        string projectEndpoint = RequireSetting(config, "Foundry:ProjectEndpoint");
        if (!Uri.TryCreate(projectEndpoint, UriKind.Absolute, out Uri? endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(endpoint.UserInfo) ||
            !string.IsNullOrEmpty(endpoint.Query) ||
            !string.IsNullOrEmpty(endpoint.Fragment) ||
            projectEndpoint.Contains('<') || projectEndpoint.Contains('>'))
        {
            throw new InvalidOperationException(
                "Foundry:ProjectEndpoint must be an HTTPS project URL without placeholders, credentials, query, or fragment.");
        }

        string agentName = config["Foundry:AgentName"] ?? DefaultAgentName;
        if (string.IsNullOrWhiteSpace(agentName))
        {
            throw new InvalidOperationException("Foundry:AgentName must not be empty.");
        }

        if (args.Length > 0 && args[0].Equals("verify", StringComparison.OrdinalIgnoreCase))
        {
            AIAgent found = await getAgent(endpoint, agentName);
            output.WriteLine("Agent verification succeeded (existence and access only).");
            output.WriteLine($"Name: {found.Name}");
            output.WriteLine($"Endpoint: {endpoint}");
            output.WriteLine("No agent was created or modified; model responses were not tested.");
            return null;
        }

        string modelDeployment = RequireSetting(config, "Foundry:ModelDeployment");
        string agentInstructions = config["Foundry:AgentInstructions"] ?? DefaultAgentInstructions;
        output.WriteLine($"Creating agent '{agentName}' on Azure AI Foundry...");
        AIAgent agent = await createAgent(endpoint, agentName, modelDeployment, agentInstructions);

        if (args.Length > 0 && args[0].Equals("deploy", StringComparison.OrdinalIgnoreCase))
        {
            output.WriteLine($"Agent '{agent.Name}' deployed successfully.");
            output.WriteLine("The agent was left in Azure AI Foundry and was not deleted.");
            return null;
        }

        return agent;
    }

    private static string RequireSetting(IConfiguration config, string key) =>
        !string.IsNullOrWhiteSpace(config[key])
            ? config[key]!
            : throw new InvalidOperationException($"{key} is not configured.");
}
