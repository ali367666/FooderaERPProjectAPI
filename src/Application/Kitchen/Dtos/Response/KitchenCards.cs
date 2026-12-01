namespace Application.Kitchen.Dtos.Response;

/// <param name="Waiting">Orders with lines the kitchen has not started.</param>
/// <param name="AveragePreparationMinutes">From start to ready, of today's lines; null when none has both times.</param>
/// <param name="CompletedToday">Orders whose kitchen lines became ready today and none is left to prepare.</param>
public record KitchenCards(int Waiting, int Preparing, int? AveragePreparationMinutes, int CompletedToday);
