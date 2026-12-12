using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class TemplatesViewModel(IDynamicFormService formService, IDynamicFormQueries formQueries, IAutomaticBackupService automaticBackupService, IDynamicFormCommands? formCommands = null) : ObservableObject
{
    private readonly IDynamicFormService _formService = formService;
    private readonly IDynamicFormQueries _formQueries = formQueries;
    private readonly IDynamicFormCommands? _formCommands = formCommands;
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
        var template = await _formService.CreateTemplateAsync(name, cancellationToken: cancellationToken);
        Templates.Add(template.Template);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return template.Template;
    }

    public async Task<int> ApplyTemplateToAllClientsAsync(EntityTemplate template, CancellationToken cancellationToken = default)
    {
        if (IsBusy) return 0;
        if (template.OwnerClientId is not null)
            throw new InvalidOperationException("Un modèle privé ne peut pas être propagé.");
        try
        {
            IsBusy = true;
            var count = _formCommands is null
                ? await _formService.ApplyTemplateToAllClientsAsync(template.Id, cancellationToken)
                : await _formCommands.ApplyTemplateToClientsAsync(template.Id, cancellationToken: cancellationToken);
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
        if (_formCommands is null)
            await _formService.DeleteTemplateAsync(template.Id, cancellationToken);
        else
            await _formCommands.DeleteTemplateAsync(template.Id, cancellationToken);
        Templates.Remove(template);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }
}
