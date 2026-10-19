namespace NeoDock.Core.Platform;

/// <summary>Whether the app starts with Windows for the current user.</summary>
public interface IAutoStart
{
    bool IsEnabled { get; }

    void SetEnabled(bool enabled);
}
