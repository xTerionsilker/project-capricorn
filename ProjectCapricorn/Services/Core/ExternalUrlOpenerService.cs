using System.Diagnostics;

namespace ProjectCapricorn.Services;

public interface IExternalUrlOpenerService
{
    void Open(string url);
}

public sealed class ExternalUrlOpenerService : IExternalUrlOpenerService
{
    public void Open(string url)
    {
        if (!IsAllowedHttpUrl(url))
        {
            throw new ArgumentException("Разрешены только внешние URL для http и https.", nameof(url));
        }

        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    internal static bool IsAllowedHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
