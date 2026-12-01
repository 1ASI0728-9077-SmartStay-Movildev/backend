using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartStay.Concierge.Application;
using Swashbuckle.AspNetCore.Annotations;

namespace SmartStay.Concierge.Interfaces.REST;

/// <summary>
/// Endpoint del asistente virtual Concierge impulsado por IA y validado con el catálogo de SmartStay.
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("SmartStay Intelligent Concierge Endpoints")]
public class ConciergeController(RecommendRooms recommendRooms, ConciergeAgent conciergeAgent) : ControllerBase
{
    /// <summary>
    /// Chat con el agente: recibe el historial de la conversación y los criterios de la última búsqueda.
    /// El agente pregunta lo que falta o busca (y vuelve a buscar) según lo que responde el huésped.
    /// </summary>
    [HttpPost("chat")]
    [AllowAnonymous]
    [SwaggerOperation(Summary = "Conversational agent: asks for missing details and searches rooms with tool calling", OperationId = "ChatWithConciergeAgent")]
    [SwaggerResponse(StatusCodes.Status200OK, "Agent reply, verified offers, criteria used and the steps the agent took.", typeof(ConciergeChatResponse))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid conversation.")]
    public async Task<IActionResult> Chat([FromBody] ConciergeChatRequest request, CancellationToken ct)
    {
        if (request.Messages is null || request.Messages.Count == 0)
        {
            return BadRequest(new { message = "Messages must contain at least one user message." });
        }

        if (request.Messages.Count > ConciergeAgent.MaxTurns * 2)
        {
            return BadRequest(new { message = $"Conversation is too long. Start a new chat (max {ConciergeAgent.MaxTurns} messages are used)." });
        }

        var last = request.Messages[^1];
        if (last is null || !string.Equals(last.Role, "user", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(last.Content))
        {
            return BadRequest(new { message = "The last message must be a non-empty user message." });
        }

        if (last.Content.Length > ConciergeAgent.MaxTurnLength)
        {
            return BadRequest(new { message = $"Message cannot exceed {ConciergeAgent.MaxTurnLength} characters." });
        }

        var response = await conciergeAgent.ExecuteAsync(request, ct);
        return Ok(response);
    }

    [HttpPost("messages")]
    [AllowAnonymous]
    [SwaggerOperation(Summary = "Send message to Concierge for assisted room discovery and recommendations", OperationId = "SendMessageToConcierge")]
    [SwaggerResponse(StatusCodes.Status200OK, "Assisted recommendation response with verified offers.", typeof(ConciergeRecommendationResponse))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request parameters.")]
    public async Task<IActionResult> SendMessage([FromBody] ConciergeRecommendationRequest request, CancellationToken ct)
    {
        if (request.CheckIn >= request.CheckOut)
        {
            return BadRequest(new { message = "CheckIn date must be before CheckOut date." });
        }

        var nights = request.CheckOut.DayNumber - request.CheckIn.DayNumber;
        if (nights is < 1 or > 30)
        {
            return BadRequest(new { message = "Stay duration must be between 1 and 30 nights for MVP." });
        }

        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 500)
        {
            return BadRequest(new { message = "Message must be provided and cannot exceed 500 characters." });
        }

        if (request.Guests is < 1 or > 10)
        {
            return BadRequest(new { message = "Guests count must be between 1 and 10." });
        }

        if (request.BudgetTotal < 0)
        {
            return BadRequest(new { message = "BudgetTotal cannot be negative." });
        }

        if (!string.IsNullOrWhiteSpace(request.Currency) && !string.Equals(request.Currency, "USD", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Only USD currency is supported for the MVP." });
        }

        var response = await recommendRooms.ExecuteAsync(request, ct);
        return Ok(response);
    }
}
