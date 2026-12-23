using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.UseCases;

/// <summary>Validates group input and delegates workspace isolation to the persistence port.</summary>
public sealed class WhatsAppGroupDirectory
{
    private readonly IWorkspaceContext _workspace;
    private readonly IWhatsAppGroupRepository _groups;

    public WhatsAppGroupDirectory(IWorkspaceContext workspace, IWhatsAppGroupRepository groups)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    }

    public async Task<IReadOnlyList<WhatsAppGroup>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _workspace.EnsureInitializedAsync(cancellationToken);
        return await _groups.GetAllAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WhatsAppGroup>> GetForContactAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty) throw new ArgumentException("Un identifiant de contact est obligatoire.", nameof(contactId));
        await _workspace.EnsureInitializedAsync(cancellationToken);
        return await _groups.GetForContactAsync(contactId, cancellationToken);
    }

    public async Task<WhatsAppGroup> SaveAsync(WhatsAppGroup group, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);
        var name = group.Name?.Trim() ?? string.Empty;
        var description = group.Description?.Trim() ?? string.Empty;
        var invite = group.InviteUrl?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 120) throw new ArgumentException("Le nom du groupe doit contenir entre 1 et 120 caractères.", nameof(group));
        if (description.Length > 1000) throw new ArgumentException("La description ne peut pas dépasser 1 000 caractères.", nameof(group));
        if (!Uri.TryCreate(invite, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.Host, "chat.whatsapp.com", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(uri.AbsolutePath.Trim('/')))
            throw new ArgumentException("Le lien doit être une invitation HTTPS chat.whatsapp.com valide.", nameof(group));

        await _workspace.EnsureInitializedAsync(cancellationToken);
        group.Name = name;
        group.Description = description;
        group.InviteUrl = uri.GetLeftPart(UriPartial.Path);
        return await _groups.SaveAsync(group, cancellationToken);
    }

    public async Task SetContactsAsync(Guid groupId, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken = default)
    {
        if (groupId == Guid.Empty) throw new ArgumentException("Un identifiant de groupe est obligatoire.", nameof(groupId));
        ArgumentNullException.ThrowIfNull(contactIds);
        if (contactIds.Any(id => id == Guid.Empty) || contactIds.Distinct().Count() != contactIds.Count)
            throw new ArgumentException("La liste des contacts contient un identifiant invalide ou dupliqué.", nameof(contactIds));
        await _workspace.EnsureInitializedAsync(cancellationToken);
        await _groups.SetContactsAsync(groupId, contactIds, cancellationToken);
    }

    public async Task AddContactAsync(Guid groupId, Guid contactId, CancellationToken cancellationToken = default)
    {
        if (groupId == Guid.Empty || contactId == Guid.Empty)
            throw new ArgumentException("Les identifiants du groupe et du contact sont obligatoires.");
        await _workspace.EnsureInitializedAsync(cancellationToken);
        await _groups.AddContactAsync(groupId, contactId, cancellationToken);
    }

    public async Task RemoveContactAsync(Guid groupId, Guid contactId, CancellationToken cancellationToken = default)
    {
        if (groupId == Guid.Empty || contactId == Guid.Empty)
            throw new ArgumentException("Les identifiants du groupe et du contact sont obligatoires.");
        await _workspace.EnsureInitializedAsync(cancellationToken);
        await _groups.RemoveContactAsync(groupId, contactId, cancellationToken);
    }

    public async Task DeleteAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        if (groupId == Guid.Empty) throw new ArgumentException("Un identifiant de groupe est obligatoire.", nameof(groupId));
        await _workspace.EnsureInitializedAsync(cancellationToken);
        await _groups.DeleteAsync(groupId, cancellationToken);
    }
}