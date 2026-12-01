namespace Application.RestaurantTable.Dtos.Response;

public record CreateRestaurantTablesBulkResponse(int Created, List<string> Names);
