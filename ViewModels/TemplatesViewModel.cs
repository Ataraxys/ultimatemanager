using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.Abstractions;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class TemplatesViewModel(IClientTemplateCatalogManagementService formService, IAutomaticBackupService automaticBackupService) : ObservableObject
{
    private readonly IClientTemplateCatalogManagementService _formService = formService;
    private readonly IAutomaticBackupService _automaticBackupService = automaticBackupService;

    public ObservableCollection<EntityTemplate> Templates { get; } = [];

    [ObservableProperty]
    private bool isBusy;

    public event EventHandler? AddRequested;
    public event EventHandler<EntityTemplate>? TemplateSelected;

    [RelayCommand]
    private Task AddAsync()
    {
        AddRequested?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task SelectAsync(EntityTemplate template)
    {
        TemplateSelected?.Invoke(this, template);
        return Task.CompletedTask;
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            Templates.Clear();
            foreach (var template in await _formService.GetTemplatesAsync(cancellationToken))
            {
                if (!string.Equals(template.Template.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
                    continue;
                Templates.Add(template.Template);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<EntityTemplate> CreateAsync(string name, CancellationToken cancellationToken = default)
    {
        var template = await _formService.CreateTemplateAsync(name, cancellationToken: cancellationToken);
        Templates.Add(template.Template);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return template.Template;
    }

    public async Task<ContactTemplatePropagationPreview> PreviewTemplateToAllClientsAsync(
        EntityTemplate template, CancellationToken cancellationToken = default)
    {
        if (IsBusy)
            throw new InvalidOperationException("Une opération sur les modèles est déjà en cours.");
        try
        {
            IsBusy = true;
            return await _formService.PreviewTemplateToAllClientsAsync(template.Id, cancellationToken);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<int> ApplyTemplateToAllClientsAsync(EntityTemplate template, CancellationToken cancellationToken = default)
    {
        if (IsBusy) return 0;
        if (string.Equals(template.EntityType, "ClientPage", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Un modèle de page ne peut pas remplacer une fiche complète.");
        if (template.OwnerEntityId is not null || (!template.IsReusable && !template.IsSystem))
            throw new InvalidOperationException("Un modèle privé ne peut pas être propagé.");
        try
        {
            IsBusy = true;
            var count = await _formService.ApplyTemplateToAllClientsAsync(template.Id, cancellationToken);
            if (count > 0) await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
            return count;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DeleteAsync(EntityTemplate template, CancellationToken cancellationToken = default)
    {
        await _formService.DeleteTemplateAsync(template.Id, cancellationToken);
        Templates.Remove(template);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }
}
