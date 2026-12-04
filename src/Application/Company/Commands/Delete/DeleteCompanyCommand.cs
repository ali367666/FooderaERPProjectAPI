using Application.Common.Responce;
using Application.Company.Dtos.Responce;
using MediatR;

namespace Application.Company.Commands.Delete;

/// <summary>Deletes a suspended company with all its data. ConfirmName is the company's name typed by the person deleting it.</summary>
public record DeleteCompanyCommand(int Id, string? ConfirmName = null) : IRequest<BaseResponse<DeleteCompanyResponce>>;
