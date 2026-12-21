using Microsoft.Extensions.DependencyInjection;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

/// <summary>
/// Creates and initializes transient meeting editor pages for modal navigation.
/// The service provider is used only at this UI composition boundary because
/// each editor needs a fresh ViewModel and a caller-specific refresh callback.
/// </summary>
public sealed class MeetingEditorPageFactory(IServiceProvider services)
{
    public async Task<MeetingEditorPage> CreateAsync(
        Guid? meetingId,
        Guid? contactId,
        DateTime? initialDate,
        Func<Task> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);

        var viewModel = services.GetRequiredService<MeetingEditorViewModel>();
        await viewModel.LoadAsync(meetingId, contactId);
        if (meetingId is null && initialDate is DateTime date)
            viewModel.MeetingDate = date.Date;

        return new MeetingEditorPage(viewModel, onChanged);
    }
}
