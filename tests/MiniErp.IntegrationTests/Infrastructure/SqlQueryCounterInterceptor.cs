using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MiniErp.Infrastructure.Persistence;

namespace MiniErp.IntegrationTests.Infrastructure;

public sealed class SqlQueryCounterInterceptor : DbCommandInterceptor
{
    private int _isTracking;
    private readonly ConcurrentQueue<string> _capturedCommands = new();

    public void StartTracking()
    {
        while (_capturedCommands.TryDequeue(out _))
        {
        }

        Interlocked.Exchange(ref _isTracking, 1);
    }

    public IReadOnlyList<string> StopTracking()
    {
        Interlocked.Exchange(ref _isTracking, 0);
        var commands = _capturedCommands.ToArray();
        while (_capturedCommands.TryDequeue(out _))
        {
        }

        return commands;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        CaptureIfTracking(command.CommandText);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        CaptureIfTracking(command.CommandText);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result)
    {
        CaptureIfTracking(command.CommandText);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        CaptureIfTracking(command.CommandText);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    private void CaptureIfTracking(string commandText)
    {
        if (Volatile.Read(ref _isTracking) == 1)
        {
            _capturedCommands.Enqueue(commandText);
        }
    }
}

public sealed class QueryCountingWebApplicationFactory : PostgresWebApplicationFactory
{
    public SqlQueryCounterInterceptor SqlCounter { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureServices(services =>
        {
            services.AddDbContext<AppDbContext>(options => options.AddInterceptors(SqlCounter));
        });
    }
}
