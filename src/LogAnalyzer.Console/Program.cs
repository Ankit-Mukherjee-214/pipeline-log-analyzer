﻿using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Text.Json;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

var aiConfig = config.GetSection("AzureAI");
string endpoint = aiConfig["Endpoint"]!;
string apiKey = aiConfig["ApiKey"]!;
string deploymentName = aiConfig["DeploymentName"]!;

if (string.IsNullOrEmpty(apiKey) || apiKey.Contains("YOUR_"))
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine("Error: Azure AI credentials are not set in appsettings.json.");
    Console.WriteLine("Please update the file with your actual Endpoint and ApiKey from the Azure portal.");
    Console.ResetColor();
    return;
}

// string logFilePath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "azurecli", "nuget-failure.log");

string logFilePath = args.Length > 0 
    ? args[0] 
    : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "azurecli", "nuget-failure.log");

if (!File.Exists(logFilePath))
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Error: Log file not found at '{logFilePath}'");
    Console.ResetColor();
    return;
}

string logContent = await File.ReadAllTextAsync(logFilePath);

string routingFeedPath = Path.Combine(AppContext.BaseDirectory, "config", "team-routing.json");
string routingFeedJson = "{}"; // fallback if file is missing

if (File.Exists(routingFeedPath))
{
    routingFeedJson = await File.ReadAllTextAsync(routingFeedPath);
    Console.WriteLine($"📋 Loaded custom team-routing feed from: {routingFeedPath}");
}
else
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine($"⚠️  No custom routing feed found at '{routingFeedPath}'. Falling back to generic team categories.");
    Console.ResetColor();
}

// v1 endpoint: bypasses AzureOpenAIClient's known bug with max_tokens vs max_completion_tokens
// for reasoning-family models (gpt-5.x, o1, o3, o4-mini, etc.)
string v1Endpoint = endpoint.TrimEnd('/') + "/openai/v1";

ChatClient chatClient = new(
    model: deploymentName,
    credential: new ApiKeyCredential(apiKey),
    options: new OpenAIClientOptions { Endpoint = new Uri(v1Endpoint) }
);

string systemPrompt ="""
You are an expert AI assistant specializing in diagnosing Azure DevOps pipeline failures.
Your task is to analyze the provided pipeline log and produce a JSON object with the following structure:
{
  "problem_summary": "A concise, one-sentence summary of the core problem.",
  "detailed_analysis": "A detailed explanation of the error, focusing on aspects a human might miss. Explain what the error codes and messages mean in context.",
  "suggested_solution": "A single string containing the step-by-step solution as a numbered plain-text list (e.g. '1. Do X\n2. Do Y'). This field must be a JSON string, NOT a JSON array.",
  "confidence_score": "A numeric confidence percentage from 0 to 100 (e.g. 87) indicating your confidence in the suggested solution, expressed as an integer followed by a percent sign, e.g. '87%'.",
  "team_to_contact": "The type of team most likely responsible for fixing this (e.g., 'DevOps Team', 'Project Team', 'Security Team', 'Infrastructure Team')."
}
Analyze the following log content and provide your response only in the specified JSON format.
""";

List<ChatMessage> messages =
[
    new SystemChatMessage(systemPrompt),
    new UserChatMessage(logContent),
];

ChatCompletionOptions options = new()
{
    MaxOutputTokenCount = 1024,
    Temperature = 0.1f, // Lower temperature for more deterministic, factual output
    // ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat(), // Removing this as it may be unsupported by the model
};

Console.WriteLine("🤖 Analyzing pipeline log with Azure AI...");

ClientResult<ChatCompletion> response;
try
{
    response = await chatClient.CompleteChatAsync(messages, options);
}
catch (ClientResultException ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"\nError: The request to Azure AI failed.");
    Console.WriteLine($"Status Code: {ex.Status}");
    Console.WriteLine($"Message: {ex.Message}");
    Console.ResetColor();
    return;
}

string responseText = response.Value.Content[0].Text;

Console.WriteLine("✅ Analysis complete!");
Console.WriteLine("----------------------------------------\n");

try
{
    var analysis = JsonSerializer.Deserialize<AnalysisResult>(responseText);

    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine($"Problem: {analysis?.ProblemSummary}");
    Console.ResetColor();

    Console.WriteLine("\n🔍 Detailed Analysis:");
    Console.WriteLine(analysis?.DetailedAnalysis);

    Console.WriteLine("\n🛠️ Suggested Solution:");
    Console.WriteLine(analysis?.SuggestedSolution);

    Console.WriteLine("\n🎯 Confidence Score:");
    Console.WriteLine(analysis?.ConfidenceScore);

    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("\n🤝 Team to Contact:");
    Console.WriteLine(analysis?.TeamToContact);
    Console.ResetColor();
}
catch (JsonException ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Error parsing AI response: {ex.Message}. Raw response below:");
    Console.ResetColor();
    Console.WriteLine(responseText);
}