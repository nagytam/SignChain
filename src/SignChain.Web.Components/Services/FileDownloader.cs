using Microsoft.JSInterop;

namespace SignChain.Web.Services;

/// <summary>Saves bytes to the user's disk through a browser download link.</summary>
public sealed class FileDownloader(IJSRuntime js)
{
    public Task SaveAsync(string fileName, byte[] bytes) =>
        js.InvokeVoidAsync("signchainDownload", fileName, Convert.ToBase64String(bytes)).AsTask();
}
