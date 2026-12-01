using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProductRating;

public record GetStoreProductRatingQuery(DateTime From, DateTime To, bool Least, int Take) : IRequest<StoreProductRatingResponse>;
