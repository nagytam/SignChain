using Microsoft.JSInterop;

namespace SignChain.Web.Services;

/// <summary>Asks the user a yes/no question in the browser before an action that discards work.</summary>
public static class Confirmation
{
    /// <summary>
    /// Returns the user's answer. If the browser cannot show the question, the answer is "no", so the
    /// action that would discard work does not run.
    /// </summary>
    public static async Task<bool> AskAsync(IJSRuntime js, string message)
    {
        try
        {
            return await js.InvokeAsync<bool>("signchainConfirm", message);
        }
        catch (JSException)
        {
            return false;
        }
    }
}
