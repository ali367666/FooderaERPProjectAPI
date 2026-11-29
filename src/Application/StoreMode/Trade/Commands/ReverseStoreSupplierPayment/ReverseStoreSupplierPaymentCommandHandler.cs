using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ReverseStoreSupplierPayment;

public class ReverseStoreSupplierPaymentCommandHandler : StorePaymentReversalHandlerBase, IRequestHandler<ReverseStoreSupplierPaymentCommand, StoreSupplierPaymentResponse>
{
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public ReverseStoreSupplierPaymentCommandHandler(
        IStoreTradeRepository trade, ICurrentUserService currentUser, IUnitOfWork unitOfWork)
    {
        _trade = trade;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<StoreSupplierPaymentResponse> Handle(ReverseStoreSupplierPaymentCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var reason = RequireReason(command.Request);

        var payment = await _trade.GetSupplierPaymentAsync(command.PaymentId, companyId, ct)
            ?? throw new NotFoundException("Ödəniş tapılmadı.");
        if (payment.ReversedAtUtc is not null)
            throw new BadRequestException("Bu ödəniş artıq ləğv edilib.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            payment.ReversedAtUtc = DateTime.UtcNow;
            payment.ReversedByUserId = _currentUser.UserId;
            payment.ReverseReason = reason;

            await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
            {
                CompanyId = companyId,
                PartyType = StoreLedgerPartyType.Supplier,
                PartyId = payment.StoreSupplierId,
                Type = StoreLedgerEntryType.PaymentReversal,
                Amount = payment.Amount,
                DocumentType = "SupplierPayment",
                DocumentId = payment.Id,
                DocumentNo = payment.DocumentNo,
                Note = $"Ödənişin ləğvi: {reason}",
                CreatedByUserId = _currentUser.UserId,
            }, ct);
            await _trade.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        var payments = await _trade.GetSupplierPaymentsAsync(companyId, payment.StoreSupplierId, ct);
        return StorePaymentService.Map(payments.First(p => p.Id == payment.Id));
    }
}
