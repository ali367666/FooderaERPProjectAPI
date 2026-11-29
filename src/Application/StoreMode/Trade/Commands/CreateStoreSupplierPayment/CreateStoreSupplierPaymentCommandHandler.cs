using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Trade.Commands.CreateStoreSupplierPayment;

public class CreateStoreSupplierPaymentCommandHandler : StoreSuppliersHandlerBase, IRequestHandler<CreateStoreSupplierPaymentCommand, StoreSupplierPaymentResponse>
{
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StorePaymentService _payments;

    public CreateStoreSupplierPaymentCommandHandler(
        IStoreTradeRepository trade, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StorePaymentService payments)
    {
        _trade = trade;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _payments = payments;
    }

    public async Task<StoreSupplierPaymentResponse> Handle(CreateStoreSupplierPaymentCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        var supplier = await _trade.GetSupplierAsync(dto.SupplierId, companyId, ct) ?? throw new BadRequestException("Təchizatçı tapılmadı.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var payment = await _payments.CreateAsync(
                supplier, dto.Amount, dto.Method, dto.PaymentDate, dto.Reference, dto.Note, dto.Allocations, null, ct);
            await _trade.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            // Allocations carry the purchase numbers for the answer.
            var payments = await _trade.GetSupplierPaymentsAsync(companyId, supplier.Id, ct);
            return StorePaymentService.Map(payments.First(p => p.Id == payment.Id));
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}
