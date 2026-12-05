using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WoopBooth;

internal sealed class LocalShare : IAsyncDisposable
{
    private readonly ConcurrentDictionary<Guid, string> downloads = new();
    private WebApplication? server;

    internal async Task<Uri> PublishAsync(string path)
    {
        if (server is null) await OpenAsync(FindAddress());
        if (downloads.Count >= 1000)
            throw new InvalidOperationException("La limite de partages de cette borne est atteinte. Relance l’événement.");
        var existing = downloads.FirstOrDefault(pair => pair.Value == path);
        Guid token = existing.Key == Guid.Empty ? Guid.NewGuid() : existing.Key;
        downloads[token] = path;
        return new Uri(new Uri(server!.Urls.Single()), $"/photo/{token:N}");
    }

    internal async Task OpenAsync(IPAddress address)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(address, 0));
        WebApplication app = builder.Build();
        app.MapGet("/photo/{token:guid}", (Guid token, HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return downloads.TryGetValue(token, out string? path) && File.Exists(path)
                ? Results.File(path, "image/jpeg", "woopbooth.jpg")
                : Results.NotFound();
        });
        try
        {
            await app.StartAsync();
            server = app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private static IPAddress FindAddress()
    {
        var choices = NetworkInterface.GetAllNetworkInterfaces()
            .Where(item => item.OperationalStatus == OperationalStatus.Up &&
                item.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet)
            .SelectMany(item => item.GetIPProperties().UnicastAddresses.Select(address => new { Interface = item, address.Address }))
            .Where(item => PrivateAddress(item.Address))
            .OrderBy(item => item.Interface.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1)
            .ToArray();
        return choices.FirstOrDefault()?.Address ??
            throw new InvalidOperationException("Connecte le PC et le téléphone au même réseau local pour utiliser le QR.");
    }

    private static bool PrivateAddress(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        byte[] bytes = address.GetAddressBytes();
        return bytes[0] == 10 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
            (bytes[0] == 192 && bytes[1] == 168);
    }

    public async ValueTask DisposeAsync()
    {
        downloads.Clear();
        if (server is null) return;
        await server.DisposeAsync();
        server = null;
    }
}
