namespace backend.DTOs;

public sealed record ChatMessage(string Role, string Content);

public sealed record ChatRequest(List<ChatMessage>? Messages);

public sealed record ChatReply(string Reply);
