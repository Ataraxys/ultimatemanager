using SQLite;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Technical boundary for the local SQLite store.
/// It exposes SQLite primitives intentionally to Infrastructure adapters only;
/// Application contracts must never depend on this interface.
/// </summary>
public interface ISqliteDatabase
{
    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task<T> ReadAsync<T>(
        Func<SQLiteAsyncConnection, Task<T>> operation,
        CancellationToken cancellationToken = default);

    Task ExecuteWriteAsync(
        Func<SQLiteAsyncConnection, Task> operation,
        CancellationToken cancellationToken = default);

    Task<T> ExecuteWriteAsync<T>(
        Func<SQLiteAsyncConnection, Task<T>> operation,
        CancellationToken cancellationToken = default);

    Task ExecuteTransactionAsync(
        Action<SQLiteConnection> operation,
        CancellationToken cancellationToken = default);
}
