using Microsoft.JSInterop;

namespace SignChain.Web.Services;

/// <summary>
/// Saves content to the user's disk through a browser download link. The content is streamed to the browser
/// in chunks, not sent as one Base64 string, so large files do not hit the size limit of a .NET string.
/// </summary>
public sealed class FileDownloader(IJSRuntime js)
{
    public Task SaveAsync(string fileName, byte[] bytes) => SaveAsync(fileName, new MemoryStream(bytes));

    /// <summary>Saves the stream's remaining bytes. The stream is disposed afterwards.</summary>
    public async Task SaveAsync(string fileName, Stream content)
    {
        using var reference = new DotNetStreamReference(content);
        await js.InvokeVoidAsync("signchainDownload", fileName, reference);
    }
}
