# Remote Play deployment

This deployment uses multiple free-tier services because no one service satisfies
the whole PS4 protocol.

## Architecture

```text
iPad Safari (Vercel PWA)
  | HTTPS API + SignalR
  v
Render web service: API/signaling (public)
  | encrypted database connection
  v
Supabase: PostgreSQL/Auth/controller preferences

iPad <-- private/LAN WebRTC or TURN --> Home backend --> PS4 UDP
                                      |
                                      +-- home PC Docker Compose
```

The video is not proxied by Vercel or Supabase. WebRTC sends it directly from the
home backend to the iPad. Controller commands use authenticated SignalR to the
home backend, which translates them into the repository's PS4 feedback protocol.

### Why the home backend is required

The PS4 Remote Play handshake/discovery and UDP streaming use the local console
network. Render web services are public HTTP/WebSocket services and do not give
the backend a LAN interface for PS4 discovery or PS4 UDP ports. The existing
Docker Compose macvlan setup therefore remains the correct $0 local streaming
path. Cloud services provide the PWA, database/Auth, and public signaling;
they do not eliminate the home component.

## Simplest setup: one home PC (recommended)

The PS4 only talks to devices on its LAN, so the backend must run at home anyway.
Running the web app there too avoids Render/Vercel entirely:

1. Copy `.env.home.example` to `.env` and fill it in (`LAN_IP` = this PC's LAN address).
2. `docker compose -f docker-compose.home.yml --env-file .env up -d --build`
3. On the iPad (same Wi-Fi) open `http://<LAN_IP>:10110`.
4. Add the PS4 **by IP address** in the bind dialog: Docker Desktop on Windows/macOS
   cannot pass LAN broadcast discovery into containers.

Supabase is optional here (login only). For play outside the home, put the PC and
iPad on a private VPN such as Tailscale and use the PC's VPN address instead.

## 1. Supabase

1. Create a Supabase project.
2. In the SQL editor or Supabase CLI, run
   `supabase/migrations/20261129000000_remote_play_config.sql`.
3. Enable Email auth in Authentication > Providers.
4. Copy the project URL and public anon key.
5. Copy the PostgreSQL connection string.

Keep the database password and service-role key out of GitHub and Vercel. The
frontend needs only the public anon key.

Free tier at the time of writing:

- 500 MB database, 5 GB egress, 50,000 MAU, two active projects.
- Free projects pause after one week of inactivity and need dashboard restore.
- Authentication and PostgreSQL are used; Storage/Realtime are not required.

## 2. PS4

1. Update PS4 system software and sign in to your PSN account.
2. Enable **Settings > Remote Play Connection Settings > Enable Remote Play**.
3. If desired, enable **Settings > Account Management > Activate as Your Primary PS4**.
4. Put the PS4 into rest mode and enable USB power and network wake settings.
5. The PS4 and home backend must share the same LAN subnet. A normal wired or
   5 GHz Wi-Fi uplink is strongly recommended.

The repository stores device/registration data in PostgreSQL. Never commit PSN
PINs, OAuth credentials, or console credentials.

## 3. Home backend

The backend is the existing `RemotePlay` ASP.NET application. On a computer that
can reach the PS4:

```bash
docker compose -f RemotePlay.Web/docker/docker-compose.yml up -d
```

Adjust the macvlan parent interface, LAN subnet, gateway, and backend IP in the
compose file. The backend needs UDP access for PS4 discovery and streaming.
Do not run only the frontend; the PS4 protocol code lives in the backend.

Set these environment variables in the backend:

```text
ASPNETCORE_ENVIRONMENT=Production
JWT__Secret=<32+ random characters>
JWT__Issuer=RemotePlay
JWT__Audience=RemotePlayClient
Supabase__Url=<your Supabase project URL>
Supabase__JwtSecret=<only if the project still uses the legacy JWT secret>
ConnectionStrings__DB=<Supabase direct or pooler PostgreSQL connection>
CORS__AllowedOrigins__0=https://<your-vercel-domain>
WebRTC__PublicIp=<LAN IP, Tailscale IP, or reachable relay address>
WebRTC__IcePortMin=40200
WebRTC__IcePortMax=40400
```

Supabase pooler URLs are suitable for a server-side backend. Keep SSL enabled.
For Linux hosts streaming above 20 Mbps, increase UDP buffers:

```bash
sudo sysctl -w net.core.rmem_max=8388608
sudo sysctl -w net.core.wmem_max=8388608
```

## 4. Render

Render is optional for local-only use, but `render.yaml` provisions an API and
signaling service.

1. Import the repository in Render.
2. Allow Blueprint rendering from `render.yaml`.
3. Set `CORS__AllowedOrigins__0`.
4. Set `ConnectionStrings__DB`.
5. Set `Supabase__Url` (and `Supabase__JwtSecret` only for legacy-secret projects).
6. Deploy.

Important Render limits:

- Free web services spin down after 15 idle minutes and need roughly a minute to
  wake.
- WebSockets/SignalR are affected by idle spin-down.
- Free services have ephemeral filesystems and no persistent disk.
- Free Render Postgres expires after 30 days; this setup intentionally uses
  Supabase PostgreSQL instead.
- Render does not expose LAN interfaces or arbitrary UDP forwarding.

For reliable long-session multiplayer, use a paid always-on Render web service.
It costs more than the $0 local setup and is not required to carry the high-
bandwidth media stream.

## 5. Vercel

1. Import the GitHub repository.
2. Set project **Root Directory** to `RemotePlay.Web`.
3. Set:

```text
VITE_API_BASE_URL=https://<render-service>.onrender.com/api
VITE_SUPABASE_URL=https://<project>.supabase.co
VITE_SUPABASE_ANON_KEY=<public anon key>
```

4. Deploy. Vercel will use `RemotePlay.Web/vercel.json`.
5. Add the final `https://...vercel.app` domain to Render CORS.

Vercel Hobby limits include one concurrent deployment and serverless execution
constraints. The frontend is static and is not implemented as a serverless proxy.

## 6. iPad

1. Open the Vercel URL in Safari.
2. Add it to the Home Screen for standalone PWA mode.
3. Enable airplane-off, Wi-Fi, and Safari cross-origin media permissions.
4. Rotate to landscape. The game view locks/orients best when installed as PWA.
5. Open Controls and tune size and opacity.
6. Keep the iPad awake and use the left/right stick plus visible face buttons.

Safari touch handling uses `touchstart`, `touchmove`, `touchend`, and
`touchcancel`. Multiple touches are independent. Controller commands are sent
through the existing SignalR `ControllerHub`, not browser keyboard events.

## 7. Networking and ICE

- **Same LAN:** Public STUN plus host/srflx candidates is usually enough.
- **Remote iPad:** Use a private VPN such as Tailscale or deploy an authenticated
  TURN server. Never publish the PS4 or backend UDP range.
- **TURN:** Set server URLs and credentials in the application's TURN settings.
  TURN credentials are relay credentials, not PSN credentials.
- **Bandwidth:** PS4 Remote Play commonly needs a stable high-Mbps link. Use 720p
  or lower and 15 Mbps or lower first. FIFA benefits from low latency more than
  maximum resolution.

Cloud backends and Vercel must not relay the RTP/WebRTC media stream unless a
dedicated relay is intentionally added and load-tested.

## 8. Verification

Run:

```bash
cd RemotePlay.Web
npm ci
npm run lint
npm test
npm run build
```

Run the backend:

```bash
dotnet restore RemotePlay.slnx
dotnet build RemotePlay.slnx
dotnet run --project RemotePlay/RemotePlay.csproj
```

Browser verification should confirm: WebRTC connected, video track received,
controller hub connected, one button press sent, and stick neutralized after
touch release. A live PS4 and iPad cannot be validated in this environment.

## Known limitations

- The system cannot be guaranteed to work for PS4 Remote Play until run against
  a real PS4 and iPad.
- Safari may reject orientation/fullscreen APIs without a user gesture or PWA
  installation.
- HEVC/H.265 support varies; H.264 is the safe choice.
- Audio conversion remains protocol-dependent and is not a substitute for local
  native PS4 streaming.
- Render free sleep and Supabase project pause can add startup delay.
- Cross-network play may require TURN or VPN; home ISP CGNAT cannot be solved
  by STUN alone.
