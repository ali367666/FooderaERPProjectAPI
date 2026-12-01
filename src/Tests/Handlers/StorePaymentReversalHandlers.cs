using MediatR;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade.Commands.ReverseStoreCustomerPayment;
using Application.StoreMode.Trade.Commands.ReverseStoreSupplierPayment;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StorePaymentReversalHandlers
{
    private readonly ReverseStoreCustomerPaymentCommandHandler _reverseStoreCustomerPaymentCommand;
    private readonly ReverseStoreSupplierPaymentCommandHandler _reverseStoreSupplierPaymentCommand;

    public StorePaymentReversalHandlers(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, IMediator mediator)
    {
        _reverseStoreCustomerPaymentCommand = new ReverseStoreCustomerPaymentCommandHandler(customers, trade, store, currentUser, unitOfWork, mediator);
        _reverseStoreSupplierPaymentCommand = new ReverseStoreSupplierPaymentCommandHandler(trade, currentUser, unitOfWork);
    }

    public Task<StoreCustomerStatementResponse> Handle(ReverseStoreCustomerPaymentCommand request, CancellationToken ct = default)
        => _reverseStoreCustomerPaymentCommand.Handle(request, ct);

    public Task<StoreSupplierPaymentResponse> Handle(ReverseStoreSupplierPaymentCommand request, CancellationToken ct = default)
        => _reverseStoreSupplierPaymentCommand.Handle(request, ct);
}
