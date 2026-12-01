namespace SmartStay.Concierge.Domain;

/// <summary>
/// Preferencias de estancia del huésped extraídas o provistas en la conversación.
/// Los filtros opcionales los usa el agente conversacional para afinar la búsqueda.
/// </summary>
public sealed record StayPreferences(
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests,
    string District,
    decimal BudgetTotal,
    string Currency = "USD",
    decimal? MaxNightlyPrice = null,
    double? MinAreaM2 = null,
    string? BedType = null,
    IReadOnlyList<string>? Amenities = null,
    int MaxResults = 3
);
