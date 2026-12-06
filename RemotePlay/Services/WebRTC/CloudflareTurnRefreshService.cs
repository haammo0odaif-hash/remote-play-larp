using System.Net.Http.Headers;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using RemotePlay.Models.Context;

namespace RemotePlay.Services.WebRTC
{
    /// <summary>
    /// Keeps the "webrtc.turn_servers" setting filled with short-lived Cloudflare TURN credentials,
    /// so video can be relayed when the browser is not on the home network.
    /// Inactive unless Cloudflare:TurnKeyId and Cloudflare:TurnKeyApiToken are configured.
    /// </summary>
    public class CloudflareTurnRefreshService : BackgroundService
    {
        private const string TurnConfigKey = "webrtc.turn_servers";
        private const int CredentialTtlSeconds = 48 * 3600;
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(12);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(5);

        private readonly IServiceProvider _serviceProvider;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<CloudflareTurnRefreshService> _logger;

        public CloudflareTurnRefreshService(
            IServiceProvider serviceProvider,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<CloudflareTurnRefreshService> logger)
        {
            _serviceProvider = serviceProvider;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var keyId = _configuration["Cloudflare:TurnKeyId"];
            var apiToken = _configuration["Cloudflare:TurnKeyApiToken"];
            // Metered Open Relay: full credentials URL, e.g. https://<app>.metered.live/api/v1/turn/credentials?apiKey=...
            var meteredUrl = _configuration["Metered:TurnCredentialsUrl"];
            bool useCloudflare = !string.IsNullOrWhiteSpace(keyId) && !string.IsNullOrWhiteSpace(apiToken);
            if (!useCloudflare && string.IsNullOrWhiteSpace(meteredUrl))
            {
                _logger.LogInformation("No TURN relay configured; video works on the local network only");
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                var delay = RefreshInterval;
                try
                {
                    var servers = useCloudflare
                        ? await FetchTurnServersAsync(keyId!.Trim(), apiToken!.Trim(), stoppingToken)
                        : await FetchMeteredTurnServersAsync(meteredUrl!.Trim(), stoppingToken);
                    await SaveAsync(servers, stoppingToken);
                    _logger.LogInformation("TURN credentials refreshed from {Provider}: {Count} relay URLs",
                        useCloudflare ? "Cloudflare" : "Metered", servers.Count);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to refresh Cloudflare TURN credentials; retrying in {Minutes} min", RetryInterval.TotalMinutes);
                    delay = RetryInterval;
                }

                try { await Task.Delay(delay, stoppingToken); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task<JArray> FetchTurnServersAsync(string keyId, string apiToken, CancellationToken ct)
        {
            var client = _httpClientFactory.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post,
                $"https://rtc.live.cloudflare.com/v1/turn/keys/{Uri.EscapeDataString(keyId)}/credentials/generate-ice-servers");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
            request.Content = new StringContent($"{{\"ttl\":{CredentialTtlSeconds}}}", Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                // Status only: the body could echo request details
                throw new InvalidOperationException($"Cloudflare TURN API returned {(int)response.StatusCode}");
            }

            return ToTurnServers(JObject.Parse(body));
        }

        private async Task<JArray> FetchMeteredTurnServersAsync(string url, CancellationToken ct)
        {
            var client = _httpClientFactory.CreateClient();
            using var response = await client.GetAsync(url, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Metered TURN API returned {(int)response.StatusCode}");
            }
            // Metered returns the iceServers array directly
            return ToTurnServers(new JObject { ["iceServers"] = JArray.Parse(body) });
        }

        /// <summary>
        /// Converts an iceServers response (Cloudflare or Metered) into the app's turn server list.
        /// Keeps turn:/turns: URLs (turns over 443 gets through strict Wi-Fi); drops STUN-only entries and port 53.
        /// </summary>
        public static JArray ToTurnServers(JObject response)
        {
            var result = new JArray();
            foreach (var server in response["iceServers"] as JArray ?? new JArray())
            {
                var username = server["username"]?.ToString();
                var credential = server["credential"]?.ToString();
                if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(credential))
                {
                    continue;
                }

                var urls = server["urls"] is JArray arr
                    ? arr.Select(u => u.ToString())
                    : new[] { server["urls"]?.ToString() ?? string.Empty };

                foreach (var url in urls.Where(u =>
                             (u.StartsWith("turn:", StringComparison.OrdinalIgnoreCase) ||
                              u.StartsWith("turns:", StringComparison.OrdinalIgnoreCase)) &&
                             !u.Contains(":53?") && !u.EndsWith(":53")))
                {
                    result.Add(new JObject { ["url"] = url, ["username"] = username, ["credential"] = credential });
                }
            }

            if (result.Count == 0)
            {
                throw new InvalidOperationException("Cloudflare TURN response contained no usable relay URLs");
            }
            return result;
        }

        private async Task SaveAsync(JArray servers, CancellationToken ct)
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<RPContext>();
            var json = new JObject { ["turnServers"] = servers };

            var setting = await context.Settings.FirstOrDefaultAsync(s => s.Key == TurnConfigKey, ct);
            if (setting == null)
            {
                context.Settings.Add(new Models.DB.Base.Settings
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Key = TurnConfigKey,
                    ValueJson = json,
                    Category = "webrtc",
                    Description = "WebRTC TURN servers (Cloudflare, refreshed automatically)",
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                setting.ValueJson = json;
                setting.UpdatedAt = DateTime.UtcNow;
            }
            await context.SaveChangesAsync(ct);
        }
    }
}
