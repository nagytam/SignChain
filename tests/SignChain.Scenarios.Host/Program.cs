using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Folder with the published WebAssembly client (its wwwroot). Defaults to the "client" folder next to this assembly.
var clientRoot = builder.Configuration["ClientRoot"]
    ?? Path.Combine(AppContext.BaseDirectory, "client", "wwwroot");

var app = builder.Build();

// Serve the published client as-is, so the fingerprinted file names resolve exactly as they do when deployed.
var clientFiles = new PhysicalFileProvider(clientRoot);
// The runtime loads .dat (ICU data) files, which have no default content type, so serve unknown types too.
var staticFiles = new StaticFileOptions { FileProvider = clientFiles, ServeUnknownFileTypes = true };
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = clientFiles });
app.UseStaticFiles(staticFiles);

// Every other path is a client-side route: send it to index.html.
app.MapFallbackToFile("index.html", staticFiles);

app.Run();

// Makes the entry point visible to WebApplicationFactory<Program> in the test project.
public partial class Program;
