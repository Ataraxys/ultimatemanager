using UltimateManager.Application.Abstractions;

namespace UltimateManager.ViewModels;

/// <summary>Presentation choices shared by structure editors and consultation menus.</summary>
public sealed record MoveChoice(string Label, StructureMoveRequest Request);

public sealed record MoveContainer(string Label, IReadOnlyList<MoveChoice> Choices);
