using Application.StoreMode.Customers.Queries.GetStoreCustomerStatement;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Customers.Commands.CreateStoreCustomerPayment;

public class CreateStoreCustomerPaymentCommandHandler : StoreCustomersHandlerBase, IRequestHandler<CreateStoreCustomerPaymentCommand, StoreCustomerStatementResponse>
{
    private readonly IUnitOfWork _unitOfWork;

    public CreateStoreCustomerPaymentCommandHandler(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreBonusExpiryService bonusExpiry)
        : base(customers, trade, store, currentUser, bonusExpiry)
    {
        _unitOfWork = unitOfWork;
    }

    /// <summary>Takes a payment towards a customer's debt at the till; cash lands in the shift's cash.</summary>
    public async Task<StoreCustomerStatementResponse> Handle(CreateStoreCustomerPaymentCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var dto = command.Request;

        var amount = R2(dto.Amount);
        if (amount <= 0)
            throw new BadRequestException("Ödəniş məbləği 0-dan böyük olmalıdır.");
        if (dto.Method is not (StorePaymentMethod.Cash or StorePaymentMethod.Card))
            throw new BadRequestException("Müştəri ödənişi nağd və ya kartla qəbul edilir.");

        var customer = await _customers.GetCustomerAsync(dto.CustomerId, companyId, ct) ?? throw new BadRequestException("Müştəri tapılmadı.");
        StoreCashShift shift;
        if (dto.RegisterId is { } registerId)
        {
            _ = await _store.GetRegisterAsync(registerId, companyId, ct) ?? throw new BadRequestException("Kassa tapılmadı.");
            shift = await _store.GetOpenShiftForRegisterAsync(registerId, ct)
                ?? throw new BadRequestException("Bu kassada açıq növbə yoxdur: pul növbənin kassasına düşür. Əvvəlcə növbəni açın.");
        }
        else
        {
            shift = await _store.GetOpenShiftForUserAsync(companyId, userId, ct)
                ?? throw new BadRequestException("Ödəniş qəbul etmək üçün əvvəlcə növbəni açın.");
        }

        var debt = await _trade.GetLedgerBalanceAsync(companyId, StoreLedgerPartyType.Customer, customer.Id, ct);
        if (amount > Math.Max(0, debt))
            throw new BadRequestException($"Müştərinin borcu {Math.Max(0, debt):0.00} AZN-dir, bundan çox ödəniş qəbul etmək olmur.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var payment = new StoreCustomerPayment
            {
                CompanyId = companyId,
                DocumentNo = Guid.NewGuid().ToString("N"),
                StoreCustomerId = customer.Id,
                Amount = amount,
                Method = dto.Method,
                StoreCashShiftId = shift.Id,
                Reference = string.IsNullOrWhiteSpace(dto.Reference) ? null : dto.Reference.Trim(),
                Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim(),
                CreatedByUserId = userId,
            };
            await _customers.AddCustomerPaymentAsync(payment, ct);
            await _customers.SaveChangesAsync(ct);
            payment.DocumentNo = $"CP-{payment.Id:D7}";

            await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
            {
                CompanyId = companyId,
                PartyType = StoreLedgerPartyType.Customer,
                PartyId = customer.Id,
                Type = StoreLedgerEntryType.CustomerPayment,
                Amount = -amount,
                DocumentType = "CustomerPayment",
                DocumentId = payment.Id,
                DocumentNo = payment.DocumentNo,
                Note = payment.Reference,
                CreatedByUserId = userId,
            }, ct);
            await _customers.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        return await StatementAsync(new GetStoreCustomerStatementQuery(customer.Id, null, null), ct);
    }
}
