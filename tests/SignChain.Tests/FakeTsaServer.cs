using System.Net;
using System.Net.Sockets;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Prng;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Tsp;
using Org.BouncyCastle.X509;

namespace SignChain.Tests;

/// <summary>
/// A local RFC 3161 time-stamping service for tests. It listens on localhost, answers
/// <c>application/timestamp-query</c> POSTs with real signed tokens, and counts the requests it serves.
/// Its certificate is self-signed, so it is never trusted by a real chain; the tests use it as a stand-in.
/// </summary>
internal sealed class FakeTsaServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly TimeStampResponseGenerator _responses;
    private readonly Task _serving;
    private int _requests;

    /// <summary>Creates and starts a server.</summary>
    public FakeTsaServer()
    {
        var port = FreePort();
        Url = $"http://localhost:{port}/tsr";
        _listener.Prefixes.Add($"http://localhost:{port}/tsr/");
        _listener.Start();

        var (privateKey, certificate) = CreateCertificate();
        var tokens = new TimeStampTokenGenerator(privateKey, certificate, TspAlgorithms.Sha256, "1.2.3.4");
        tokens.SetCertificates(Org.BouncyCastle.Utilities.Collections.CollectionUtilities.CreateStore(new[] { certificate }));
        _responses = new TimeStampResponseGenerator(tokens, TspAlgorithms.Allowed);

        _serving = Task.Run(ServeAsync);
    }

    /// <summary>The URL to pass as the timestamp authority.</summary>
    public string Url { get; }

    /// <summary>How many requests the server has answered.</summary>
    public int Requests => Volatile.Read(ref _requests);

    public void Dispose()
    {
        _listener.Close();
        try
        {
            _serving.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // The listener was closed while waiting for a request; that is the expected way to stop.
        }
    }

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            try
            {
                using var body = new MemoryStream();
                await context.Request.InputStream.CopyToAsync(body);
                var request = new TimeStampRequest(body.ToArray());
                var reply = _responses.Generate(request, BigInteger.One, DateTime.UtcNow).GetEncoded();

                Interlocked.Increment(ref _requests);
                context.Response.StatusCode = 200;
                context.Response.ContentType = "application/timestamp-reply";
                await context.Response.OutputStream.WriteAsync(reply);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                context.Response.StatusCode = 400;
            }
            finally
            {
                context.Response.Close();
            }
        }
    }

    private static (AsymmetricKeyParameter PrivateKey, X509Certificate Certificate) CreateCertificate()
    {
        var random = new SecureRandom(new DigestRandomGenerator(new Org.BouncyCastle.Crypto.Digests.Sha256Digest()));
        var generator = new RsaKeyPairGenerator();
        generator.Init(new KeyGenerationParameters(random, 2048));
        var keys = generator.GenerateKeyPair();

        var subject = new Org.BouncyCastle.Asn1.X509.X509Name("CN=SignChain test TSA");
        var certGenerator = new X509V3CertificateGenerator();
        certGenerator.SetSerialNumber(BigInteger.One);
        certGenerator.SetIssuerDN(subject);
        certGenerator.SetSubjectDN(subject);
        certGenerator.SetNotBefore(DateTime.UtcNow.AddDays(-1));
        certGenerator.SetNotAfter(DateTime.UtcNow.AddDays(30));
        certGenerator.SetPublicKey(keys.Public);
        certGenerator.AddExtension(X509Extensions.ExtendedKeyUsage, true,
            new ExtendedKeyUsage(KeyPurposeID.id_kp_timeStamping));

        var certificate = certGenerator.Generate(new Asn1SignatureFactory("SHA256WithRSA", keys.Private));
        return (keys.Private, certificate);
    }

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }
}
