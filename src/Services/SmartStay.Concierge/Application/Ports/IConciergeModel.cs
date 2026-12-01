using System.Text.Json.Nodes;

namespace SmartStay.Concierge.Application.Ports;

/// <summary>
/// Puerto para el modelo de lenguaje (DeepSeek u otro proveedor LLM).
/// Genera respuestas explicativas o clasificaciones JSON estructuradas.
/// </summary>
public interface IConciergeModel
{
    /// <summary>Indica si hay una API key configurada para llamar al modelo.</summary>
    bool IsConfigured { get; }

    Task<string> CompleteJsonAsync(string systemPrompt, string userPrompt, CancellationToken ct = default);
    Task<string> CompleteChatAsync(string systemPrompt, string userMessage, CancellationToken ct = default);

    /// <summary>
    /// Un paso del agente: envía la conversación y las herramientas disponibles (formato OpenAI/DeepSeek)
    /// y devuelve el mensaje del asistente, que puede traer <c>tool_calls</c>. Devuelve null si el modelo falla.
    /// </summary>
    Task<JsonObject?> ChatWithToolsAsync(JsonArray messages, JsonArray tools, CancellationToken ct = default);
}
