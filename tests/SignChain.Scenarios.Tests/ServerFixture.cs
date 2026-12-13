using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SignChain.Scenarios.Tests;

// Hosts SignChain.Scenarios.Host in process on a real Kestrel port, so that Playwright's browser can reach it.
// The host serves the WebAssembly client, so the browser runs the client against this in-process server.
public sealed class ServerFixture : WebApplicationFactory<Program>
{
    private Uri? _serverAddress;

    public ServerFixture()
    {
        UseKestrel(0); // dynamic port
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ClientRoot", Path.Combine(AppContext.BaseDirectory, "client", "wwwroot"));
    }

    public Uri ServerAddress
    {
        get
        {
            if (_serverAddress is null)
            {
                // Creating a client starts the host; its base address is the Kestrel address.
                using var client = CreateDefaultClient();
                _serverAddress = client.BaseAddress!;
            }

            return _serverAddress;
        }
    }
}
