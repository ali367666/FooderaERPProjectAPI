using Application.StoreMode.Reports.Dtos.Request;
using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreSalesMatrix;

public record GetStoreSalesMatrixQuery(StoreSalesMatrixRequest Request) : IRequest<StoreSalesMatrixResponse>;
