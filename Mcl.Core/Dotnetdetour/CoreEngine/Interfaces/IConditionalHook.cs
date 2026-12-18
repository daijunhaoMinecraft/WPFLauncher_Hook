namespace Mcl.Core.Dotnetdetour.CoreEngine.Interfaces;

/// <summary>
/// Marks a hook that belongs to an opt-in feature. Conditional hooks are skipped by both
/// staged and full installation while their feature is disabled, so the default path is
/// not detoured at all.
/// </summary>
public interface IConditionalHook
{
    bool IsEnabled { get; }
}
