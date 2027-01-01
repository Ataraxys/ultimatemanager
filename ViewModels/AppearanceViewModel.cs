using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;

namespace UltimateManager.ViewModels;

public sealed record TagPaletteOption(int ColorIndex, Color BackgroundColor, Color ForegroundColor);

public sealed class AppearanceViewModel : ObservableObject
{
    private readonly IWorkspaceTagCatalog _tagCatalog;
    private bool _isLoading;
    private string? _errorMessage;

    public AppearanceViewModel(IWorkspaceTagCatalog tagCatalog)
    {
        _tagCatalog = tagCatalog ?? throw new ArgumentNullException(nameof(tagCatalog));
        Palette =
        [
            new(1, Color.FromArgb("#E5F0FF"), Color.FromArgb("#174A91")),
            new(2, Color.FromArgb("#F0E9FF"), Color.FromArgb("#5932A5")),
            new(3, Color.FromArgb("#FFEAE5"), Color.FromArgb("#9A3827")),
            new(4, Color.FromArgb("#DFF6F0"), Color.FromArgb("#12634F")),
            new(5, Color.FromArgb("#FFF2D6"), Color.FromArgb("#805000")),
            new(6, Color.FromArgb("#FCE7F1"), Color.FromArgb("#922653")),
            new(7, Color.FromArgb("#E5F4E4"), Color.FromArgb("#28602A")),
            new(8, Color.FromArgb("#E1F2F8"), Color.FromArgb("#15556B")),
            new(9, Color.FromArgb("#F1EEE7"), Color.FromArgb("#5F5140")),
            new(10, Color.FromArgb("#E9ECF3"), Color.FromArgb("#3F4A60"))
        ];
    }

    public ObservableCollection<WorkspaceTag> Tags { get; } = [];
    public IReadOnlyList<TagPaletteOption> Palette { get; }
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasTags => Tags.Count > 0;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (IsLoading)
            return;

        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var tags = await _tagCatalog.GetAllAsync(cancellationToken);
            Tags.Clear();
            foreach (var tag in tags.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
                Tags.Add(tag);
            OnPropertyChanged(nameof(HasTags));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Impossible de charger les tags : {exception.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task SetTagColorAsync(Guid tagId, int colorIndex, CancellationToken cancellationToken = default)
    {
        ErrorMessage = null;
        try
        {
            var updated = await _tagCatalog.SetColorAsync(tagId, colorIndex, cancellationToken);
            for (var index = 0; index < Tags.Count; index++)
            {
                if (Tags[index].Id == tagId)
                {
                    Tags[index] = updated;
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            ErrorMessage = $"La couleur du tag n’a pas pu être enregistrée : {exception.Message}";
        }
    }
}
