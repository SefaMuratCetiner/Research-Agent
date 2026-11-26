namespace ResearchAgent.Ai.Abstractions.TextGeneration;

public sealed record ChatMessage(ChatRole Role, string Content);
