using System.Data.Common;
using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// Tells the database's change capture that what is written now is an offline change of the menu or the halls. The
/// setting lasts as long as the connection is open; the pool resets it on return.
/// </summary>
public class OfflineEditConnectionInterceptor : DbConnectionInterceptor
{
    private const string Mark = "SET foodera.offline_edit = 'on'";

    private readonly ICloudDataGuard _guard;

    public OfflineEditConnectionInterceptor(ICloudDataGuard guard)
    {
        _guard = guard;
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (!_guard.OfflineEdit)
            return;
        using var command = connection.CreateCommand();
        command.CommandText = Mark;
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (!_guard.OfflineEdit)
            return;
        await using var command = connection.CreateCommand();
        command.CommandText = Mark;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
