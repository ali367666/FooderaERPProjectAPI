using System.Globalization;
using System.Text.RegularExpressions;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.ScaleDevice.Dtos;
using MediatR;

namespace Application.ScaleDevice.Commands.ReadWeight;

public class ReadScaleWeightCommandHandler : IRequestHandler<ReadScaleWeightCommand, ScaleWeightResponse>
{
    private const string DefaultPattern = @"(?<weight>-?\d+([.,]\d+)?)\s*(kg|g)?\s*[\r\n\x03]";

    private readonly IScaleDeviceRepository _repository;
    private readonly IScaleReader _reader;
    private readonly ICurrentUserService _currentUserService;

    public ReadScaleWeightCommandHandler(
        IScaleDeviceRepository repository, IScaleReader reader, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _reader = reader;
        _currentUserService = currentUserService;
    }

    public async Task<ScaleWeightResponse> Handle(ReadScaleWeightCommand request, CancellationToken cancellationToken)
    {
        var device = await _repository.GetByIdAsync(request.Id, _currentUserService.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Tərəzi tapılmadı.");
        if (!device.IsActive)
            throw new BadRequestException("Bu tərəzi deaktivdir.");
        if (string.IsNullOrWhiteSpace(device.ReadHost) || device.ReadPort is null
            || !ScaleSettingsRule.IsLocalNetworkAddress(device.ReadHost))
            throw new BadRequestException("Bu tərəzi üçün oxuma ünvanı və portu yazılmayıb.");

        var pattern = new Regex(
            string.IsNullOrWhiteSpace(device.ReadPattern) ? DefaultPattern : device.ReadPattern,
            RegexOptions.None, TimeSpan.FromSeconds(1));

        var answer = await _reader.ReadAsync(
            device.ReadHost, device.ReadPort.Value, device.ReadCommand, pattern.IsMatch, cancellationToken);

        var match = pattern.Match(answer);
        var found = match.Groups["weight"] is { Success: true } named ? named.Value
            : match.Groups.Count > 1 ? match.Groups[1].Value : match.Value;

        if (!match.Success || !decimal.TryParse(
                found.Replace(',', '.').Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var weight))
            throw new BadRequestException($"Tərəzinin cavabından çəki oxunmadı. Cavab: {Printable(answer)}");

        return new ScaleWeightResponse { Weight = weight, Raw = Printable(answer) };
    }

    private static string Printable(string answer)
    {
        var text = new string(answer.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return text.Length > 200 ? text[..200] : text;
    }
}
