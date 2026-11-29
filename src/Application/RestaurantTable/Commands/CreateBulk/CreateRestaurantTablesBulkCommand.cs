using Application.RestaurantTable.Dtos.Request;
using Application.RestaurantTable.Dtos.Response;
using FluentValidation;
using MediatR;

namespace Application.RestaurantTables.Commands.CreateBulk;

public record CreateRestaurantTablesBulkCommand(CreateRestaurantTablesBulkRequest Request)
    : IRequest<CreateRestaurantTablesBulkResponse>;
