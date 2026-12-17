using Microsoft.AspNetCore.Components;

namespace SignChain.Web.Services;

/// <summary>
/// The help panel: whether it is open and which topic it shows. Opening it without a topic shows the topic of the
/// page on screen, so the help always matches where the user is. Field-level links open a specific topic.
/// </summary>
public sealed class HelpService(NavigationManager navigation)
{
    public bool IsOpen { get; private set; }

    /// <summary>The topic the panel shows.</summary>
    public string TopicId { get; private set; } = HelpTopics.Start;

    /// <summary>Raised when the panel opens, closes or changes topic.</summary>
    public event Action? Changed;

    /// <summary>Opens the panel on <paramref name="topicId"/>, or on the current page's topic when it is null.</summary>
    public void Open(string? topicId = null)
    {
        TopicId = topicId ?? HelpTopics.ForPath(navigation.ToBaseRelativePath(navigation.Uri));
        IsOpen = true;
        Changed?.Invoke();
    }

    /// <summary>Opens the panel on the current page's topic, or closes it when it is open.</summary>
    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        Changed?.Invoke();
    }
}
