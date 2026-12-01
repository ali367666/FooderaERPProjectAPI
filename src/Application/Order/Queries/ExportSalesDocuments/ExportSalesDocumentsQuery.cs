using Application.Order.Dtos.Request;
using MediatR;

namespace Application.Order.Queries.ExportSalesDocuments;

/// <summary>The same list as a CSV file (Excel opens it directly).</summary>
public record ExportSalesDocumentsQuery(SalesDocumentsRequest Request) : IRequest<byte[]>;
