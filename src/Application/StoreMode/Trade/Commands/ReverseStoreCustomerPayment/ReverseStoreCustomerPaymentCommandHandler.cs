using Application.StoreMode.Customers.Queries.GetStoreCustomerStatement;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ReverseStoreCustomerPayment;

public class ReverseStoreCustomerPaymentCommandHandler : StorePaymentReversalHandlerBase, IRequestHandler<ReverseStoreCustomerPaymentCommand, StoreCustomerStatementResponse>
{
    private readonly IStoreCustomerRepository _customers;
    private readonly IStoreTradeRepository _trade;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMediator _mediator;

    public ReverseStoreCustomerPaymentCommandHandler(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, IMediator mediator)
    {
        _customers = customers;
        _trade = trade;
        _store = store;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _mediator = mediator;
    }

    public async Task<StoreCustomerStatementResponse> Handle(ReverseStoreCustomerPaymentCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var reason = RequireReason(command.Request);

        var payment = await _customers.GetCustomerPaymentAsync(command.PaymentId, companyId, ct)
            ?? throw new NotFoundException("Ödəniş tapılmadı.");
        if (payment.ReversedAtUtc is not null)
            throw new BadRequestException("Bu ödəniş artıq ləğv edilib.");

        var shift = await _store.GetShiftAsync(payment.StoreCashShiftId, companyId, ct);
        if (shift is null || shift.Status != StoreShiftStatus.Open)
            throw new BadRequestException("Ödənişin növbəsi bağlanıb; ləğv etmək olmur.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            payment.ReversedAtUtc = DateTime.UtcNow;
            payment.ReversedByUserId = _currentUser.UserId;
            payment.ReverseReason = reason;

            await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
            {
                CompanyId = companyId,
                PartyType = StoreLedgerPartyType.Customer,
                PartyId = payment.StoreCustomerId,
                Type = StoreLedgerEntryType.PaymentReversal,
                Amount = payment.Amount,
                DocumentType = "CustomerPayment",
                DocumentId = payment.Id,
                DocumentNo = payment.DocumentNo,
                Note = $"Ödənişin ləğvi: {reason}",
                CreatedByUserId = _currentUser.UserId,
            }, ct);
            await _customers.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        return await _mediator.Send(new GetStoreCustomerStatementQuery(payment.StoreCustomerId, null, null), ct);
    }
}
