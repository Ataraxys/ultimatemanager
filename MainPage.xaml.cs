using UltimateManager.Services;

namespace UltimateManager;

public partial class MainPage : ContentPage
{
    private readonly ICompleteBackupService _backupService;
    private bool _isExporting;

    public MainPage(ICompleteBackupService backupService)
    {
        InitializeComponent();
        _backupService = backupService ?? throw new ArgumentNullException(nameof(backupService));
    }

    private async void OnContactsClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//Contacts");
    }

    private async void OnAgendaClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//Agenda");
    }

    private async void OnBackupClicked(object? sender, EventArgs e)
    {
        if (_isExporting)
            return;

        _isExporting = true;
        BackupButton.IsEnabled = false;
        BackupButton.Text = "Préparation…";
        BackupStatusLabel.Text = "Création de l’archive complète…";

        try
        {
            await _backupService.CreateAndShareAsync();
            BackupStatusLabel.Text = "Archive préparée. Choisissez Drive ou un emplacement local dans le menu qui vient de s’ouvrir.";
        }
        catch (Exception exception)
        {
            BackupStatusLabel.Text = $"La sauvegarde n’a pas pu être préparée : {exception.Message}";
        }
        finally
        {
            _isExporting = false;
            BackupButton.IsEnabled = true;
            BackupButton.Text = "Exporter une sauvegarde";
        }
    }
}
