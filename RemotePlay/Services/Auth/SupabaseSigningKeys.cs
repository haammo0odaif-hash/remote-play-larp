using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace RemotePlay.Services.Auth
{
    /// <summary>
    /// Resolves Supabase JWT signing keys: the project's public JWKS (asymmetric keys)
    /// plus, for projects still on the legacy shared secret, a symmetric key.
    /// </summary>
    public sealed class SupabaseSigningKeys
    {
        private static readonly TimeSpan CacheFor = TimeSpan.FromHours(1);
        private static readonly TimeSpan MinRefetch = TimeSpan.FromMinutes(5); // unknown kids can't force a fetch storm
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

        private readonly string _jwksUrl;
        private readonly SecurityKey? _legacyKey;
        private readonly object _lock = new();
        private IList<SecurityKey> _keys = Array.Empty<SecurityKey>();
        private DateTime _fetchedAt = DateTime.MinValue;
        private DateTime _lastAttempt = DateTime.MinValue;

        public SupabaseSigningKeys(string supabaseUrl, string? legacyJwtSecret)
        {
            _jwksUrl = $"{supabaseUrl.TrimEnd('/')}/auth/v1/.well-known/jwks.json";
            if (!string.IsNullOrWhiteSpace(legacyJwtSecret))
            {
                _legacyKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(legacyJwtSecret));
            }
        }

        public IEnumerable<SecurityKey> Resolve(string? kid)
        {
            var keys = GetKeys(forceIfMissing: kid);
            var matched = string.IsNullOrEmpty(kid) ? keys : keys.Where(k => k.KeyId == kid).ToList();
            return _legacyKey is null ? matched : matched.Append(_legacyKey);
        }

        private IList<SecurityKey> GetKeys(string? forceIfMissing)
        {
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                var missing = !string.IsNullOrEmpty(forceIfMissing) && _keys.All(k => k.KeyId != forceIfMissing);
                var due = now - _fetchedAt > CacheFor || missing;
                if (due && now - _lastAttempt > MinRefetch)
                {
                    _lastAttempt = now;
                    try
                    {
                        // shortcut: sync fetch inside the resolver (it has no async overload); runs at most once per 5 min
                        var json = Http.GetStringAsync(_jwksUrl).GetAwaiter().GetResult();
                        _keys = new JsonWebKeySet(json).GetSigningKeys();
                        _fetchedAt = now;
                    }
                    catch (Exception)
                    {
                        // keep the previous keys; a Supabase outage should not drop already-known keys
                    }
                }
                return _keys;
            }
        }
    }
}
