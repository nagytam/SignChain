using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace SignChain.Web.Services;

/// <summary>
/// Moves the keyboard focus to an element that has just appeared after an action: an error message, a result or a
/// heading. Focus brings the element into view and makes screen readers announce it, so the user does not have to
/// scroll back to find out what happened.
/// </summary>
public static class ElementFocus
{
    /// <summary>Focuses the element if it is on the page. Focus is a convenience, so a failure here is ignored.</summary>
    public static async Task TryFocusAsync(ElementReference element)
    {
        try
        {
            await element.FocusAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSException)
        {
            // The element was not rendered or the page is closing; the message is still shown.
        }
    }
}
