using System.Net.NetworkInformation;

namespace SkinHolderDesktop.Utils;

public static class ConnectionPing
{
    public static async Task<long> GetPingTimeAsync(string url)
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        try
        {
            using var ping = new Ping();

            var reply = await ping.SendPingAsync(url).ConfigureAwait(false);

            if (reply.Status == IPStatus.Success) return reply.RoundtripTime;

            return -1;
        }
        catch
        {
            return -1;
        }
    }
}
