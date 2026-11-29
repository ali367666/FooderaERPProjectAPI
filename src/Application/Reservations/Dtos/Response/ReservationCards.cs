namespace Application.Reservations.Dtos.Response;

/// <param name="Count">Cancelled ones are left out.</param>
/// <param name="Arrived">Seated or completed.</param>
public record ReservationCards(int Count, int ExpectedGuests, int Banquets, int Arrived);
