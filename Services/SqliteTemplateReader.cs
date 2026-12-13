using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Loads a complete template definition graph from the local SQLite store.
/// It is read-only and does not own initialization or transaction lifecycle.
/// </summary>
internal sealed class SqliteTemplateReader
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteTemplateReader(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
    }

    internal async Task<TemplateDefinition> LoadAsync(EntityTemplate template, CancellationToken cancellationToken)
    {
        return await _database.ReadAsync(async connection =>
        {
            var current = await connection.FindAsync<EntityTemplate>(template.Id);
            if (current is null || current.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                return null;
            }

            var blocks = await connection.Table<BlockDefinition>()
                .Where(block => block.TemplateId == current.Id)
                .OrderBy(block => block.DisplayOrder)
                .ToListAsync();
            var models = new List<BlockDefinitionModel>(blocks.Count);
            foreach (var block in blocks)
            {
                var fields = await connection.Table<FieldDefinition>()
                    .Where(field => field.BlockDefinitionId == block.Id)
                    .OrderBy(field => field.DisplayOrder)
                    .ToListAsync();
                models.Add(new BlockDefinitionModel { Block = block, Fields = fields });
            }

            return new TemplateDefinition { Template = current, Blocks = models };
        }, cancellationToken) ?? throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
    }
}
