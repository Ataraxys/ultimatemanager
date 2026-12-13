namespace UltimateManager.Application.Backups;

/// <summary>
/// Copies a local attachment into a destination stream without leaking file-system details
/// into the backup orchestration contract.
/// </summary>
public interface IBackupAttachmentReader
{
    Task CopyToAsync(
        string filePath,
        string displayFileName,
        Stream destination,
        CancellationToken cancellationToken = default);
}
