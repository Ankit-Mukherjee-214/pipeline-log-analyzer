﻿using Azure;
using Azure.AI.OpenAI;
using Microsoft.Extensions.Configuration;
using Azure.AI.OpenAI.Chat; // Add this line
using System.Text.Json;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json")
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

string logFilePath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "azurecli", "nuget-failure.log");
if (!File.Exists(logFilePath))
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Error: Log file not found at '{logFilePath}'");
    Console.ResetColor();
    return;
}

string logContent = await File.ReadAllTextAsync(logFilePath);

var client = new OpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey));

string systemPrompt = """
You are an expert AI assistant specializing in diagnosing Azure DevOps pipeline failures.
Your task is to analyze the provided pipeline log and produce a JSON object with the following structure:
{
  "problem_summary": "A concise, one-sentence summary of the core problem.",
  "detailed_analysis": "A detailed explanation of the error, focusing on aspects a human might miss. Explain what the error codes and messages mean in context.",
  "suggested_solution": "Provide a step-by-step solution to fix the issue.",
  "confidence_score": "A score of 'Low', 'Medium', or 'High' indicating your confidence in the suggested solution.",
  "team_to_contact": "The type of team most likely responsible for fixing this (e.g., 'DevOps Team', 'Project Team', 'Security Team', 'Infrastructure Team')."
}
Analyze the following log content and provide your response only in the specified JSON format.
""";

var chatCompletionsOptions = new ChatCompletionsOptions()
{
    DeploymentName = deploymentName,
    Messages =
    {
        new ChatRequestSystemMessage(systemPrompt),
        new ChatRequestUserMessage(logContent),
    },
    MaxCompletionTokens = 1024,
    Temperature = 0.1f, // Lower temperature for more deterministic, factual output
    // ResponseFormat = ChatCompletionsResponseFormat.JsonObject, // Removing this as it may be unsupported by the model
};

Console.WriteLine("🤖 Analyzing pipeline log with Azure AI...");

Response<ChatCompletions> response;
try
{
    response = await client.GetChatCompletionsAsync(chatCompletionsOptions);
}
catch (RequestFailedException ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"\nError: The request to Azure AI failed.");
    Console.WriteLine($"Status Code: {ex.Status}");
    Console.WriteLine($"Message: {ex.Message}");
    Console.ResetColor();
    return;
}

ChatResponseMessage responseMessage = response.Value.Choices[0].Message;

Console.WriteLine("✅ Analysis complete!");
Console.WriteLine("----------------------------------------\n");

try
{
    // The AI's response is a string of JSON, so we parse it.
    using var jsonDoc = JsonDocument.Parse(responseMessage.Content);
    var root = jsonDoc.RootElement;

    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine($"Problem: {root.GetProperty("problem_summary").GetString()}");
    Console.ResetColor();

    Console.WriteLine("\n🔍 Detailed Analysis:");
    Console.WriteLine(root.GetProperty("detailed_analysis").GetString());

    Console.WriteLine("\n🛠️ Suggested Solution:");
    Console.WriteLine(root.GetProperty("suggested_solution").GetString());

    Console.WriteLine("\n🎯 Confidence Score:");
    Console.WriteLine(root.GetProperty("confidence_score").GetString());

    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("\n🤝 Team to Contact:");
    Console.WriteLine(root.GetProperty("team_to_contact").GetString());
    Console.ResetColor();
}
catch (JsonException ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Error parsing AI response: {ex.Message}. Raw response below:");
    Console.ResetColor();
    Console.WriteLine(responseMessage.Content);
}
