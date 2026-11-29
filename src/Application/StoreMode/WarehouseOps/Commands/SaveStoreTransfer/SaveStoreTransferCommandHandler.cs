using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.SaveStoreTransfer;

public class SaveStoreTransferCommandHandler : StoreTransfersHandlerBase, IRequestHandler<SaveStoreTransferCommand, StoreTransferResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public SaveStoreTransferCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreTransferResponse> Handle(SaveStoreTransferCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        await _access.EnsureAnyWarehouseAsync(ct, dto.FromWarehouseId, dto.ToWarehouseId);
        if (dto.FromWarehouseId == dto.ToWarehouseId)
            throw new BadRequestException("Göndərən və qəbul edən anbar eyni ola bilməz.");
        if (!await _store.WarehouseExistsAsync(companyId, dto.FromWarehouseId, ct) || !await _store.WarehouseExistsAsync(companyId, dto.ToWarehouseId, ct))
            throw new BadRequestException("Anbar tapılmadı.");
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new BadRequestException("Transfer ən azı bir sətir içərməlidir.");
        if (dto.Lines.GroupBy(l => l.ProductId).Any(g => g.Count() > 1))
            throw new BadRequestException("Eyni məhsul iki sətirdə yazılıb.");

        var products = (await _store.GetProductsByIdsAsync(companyId, dto.Lines.Select(l => l.ProductId).ToList(), ct)).ToDictionary(p => p.Id);
        var lines = new List<StoreTransferLine>();
        foreach (var l in dto.Lines)
        {
            if (!products.TryGetValue(l.ProductId, out var product))
                throw new BadRequestException("Sətirdəki məhsullardan biri tapılmadı.");
            if (l.Quantity <= 0)
                throw new BadRequestException($"\"{product.Name}\" üçün miqdar 0-dan böyük olmalıdır.");
            if (product.Unit == UnitOfMeasure.Piece && l.Quantity != Math.Floor(l.Quantity))
                throw new BadRequestException($"\"{product.Name}\" ədədlə köçürülür, miqdar tam olmalıdır.");

            var serials = (l.SerialNumbers ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            lines.Add(new StoreTransferLine
            {
                StoreProductId = product.Id,
                Quantity = l.Quantity,
                SerialNumbers = serials.Count == 0 ? null : string.Join(",", serials),
            });
        }

        StoreTransfer transfer;
        if (command.Id is { } id)
        {
            transfer = await _ops.GetTransferAsync(id, companyId, ct) ?? throw new NotFoundException("Transfer tapılmadı.");
            if (transfer.Status is not (StoreTransferStatus.Draft or StoreTransferStatus.Pending))
                throw new BadRequestException("Göndərilmiş transferi dəyişmək olmaz.");
            foreach (var old in transfer.Lines.ToList())
                _ops.RemoveTransferLine(old);
            transfer.Lines.Clear();
        }
        else
        {
            transfer = new StoreTransfer { CompanyId = companyId, DocumentNo = Guid.NewGuid().ToString("N"), CreatedByUserId = _currentUser.UserId };
            await _ops.AddTransferAsync(transfer, ct);
        }

        transfer.FromWarehouseId = dto.FromWarehouseId;
        transfer.ToWarehouseId = dto.ToWarehouseId;
        transfer.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        transfer.Status = StoreTransferStatus.Draft;
        foreach (var line in lines)
            transfer.Lines.Add(line);

        await _ops.SaveChangesAsync(ct);
        if (command.Id is null)
        {
            transfer.DocumentNo = $"TR-{transfer.Id:D6}";
            await _ops.SaveChangesAsync(ct);
        }

        var saved = await _ops.GetTransferAsync(transfer.Id, companyId, ct) ?? transfer;
        return await MapAsync(saved, true, ct);
    }
}
