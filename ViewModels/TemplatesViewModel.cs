using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class TemplatesViewModel(IDynamicFormQueries formQueries, IDynamicFormCommands formCommands, IAutomaticBackupService automaticBackupService) : ObservableObject
{
    private readonly IDynamicFormQueries _formQueries = formQueries;
    private readonly IDynamicFormCommands _formCommands = formCommands;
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
            var templates = await _formQueries.GetTemplatesAsync(cancellationToken);
            foreach (var template in templates)
            {
                Templates.Add(new EntityTemplate
                {
                    Id = template.Id,
                    Name = template.Name,
                    EntityType = template.EntityType,
                    OwnerClientId = template.OwnerClientId,
                    IsSystem = template.IsSystem,
                    IsReusable = template.IsReusable
                });
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<EntityTemplate> CreateAsync(string name, CancellationToken cancellationToken = default)
    {
        var template = await _formCommands.CreateTemplateAsync(name, cancellationToken: cancellationToken);
        var model = new EntityTemplate
        {
            Id = template.Id,
            WorkspaceId = template.WorkspaceId,
            Name = template.Name,
            EntityType = template.EntityType,
            OwnerClientId = template.OwnerClientId,
            IsSystem = template.IsSystem,
            IsReusable = template.IsReusable
        };
        Templates.Add(model);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return model;
    }

    public async Task<int> ApplyTemplateToAllClientsAsync(EntityTemplate template, CancellationToken cancellationToken = default)
    {
        if (IsBusy) return 0;
        if (template.OwnerClientId is not null)
            throw new InvalidOperationException("Un modèle privé ne peut pas être propagé.");
        try
        {
            IsBusy = true;
            var count = await _formCommands.ApplyTemplateToClientsAsync(
                template.Id, cancellationToken: cancellationToken);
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
        await _formCommands.DeleteTemplateAsync(template.Id, cancellationToken);
        Templates.Remove(template);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }
}
