# Account and artwork service

Cloudflare Worker + D1. Production clients use `https://nowcast.e3x4i.cc`. This folder contains server code, not production secrets or user records.

## Self-hosting

1. Install Node.js and Wrangler. Authenticate to your own Cloudflare account.
2. Create a D1 database: `npx wrangler d1 create nowcast-accounts`.
3. Copy `wrangler.example.jsonc` to `wrangler.jsonc`. Set your custom domain, public origin, Discord application client ID and D1 database ID. Use HTTPS.
4. In the Discord Developer Portal, add the exact redirect URI `https://YOUR_DOMAIN/auth/discord/callback`.
5. Set the client secret with `npx wrangler secret put DISCORD_CLIENT_SECRET`. Never commit it.
6. Apply the schema: `npx wrangler d1 execute nowcast-accounts --remote --file=schema.sql`.
7. Deploy: `npx wrangler deploy`. Check `/health`.
8. For your own client build, change `AccountClient.Origin` and `Hosts.UploadBase` / `Hosts.ImageBase` to the same origin. Do not mix login and cover origins.

The client uses a proof-key login flow. Discord OAuth tokens are exchanged only on the Worker. Client sessions are hashed in D1; the Windows client protects its own session using DPAPI. No Discord password or user token is needed.

Artwork accepts PNG, JPEG and GIF uploads up to 2 MB without account sign-in. Guest requests require the client installation identifier; Cloudflare supplies the connection address. Rate counters limit each connection to 20 attempts per minute and the service to 120 per minute. Guest storage quotas are grouped by a daily connection hash, so changing the installation identifier does not reset the quota. Raw connection addresses are not stored in D1. Rate counters expire and are cleaned by the scheduled trigger. Existing session-authenticated uploads remain compatible. It stores bounded chunks in D1 with per-account and global quotas. Player covers expire after one hour, manually selected pictures after six hours, unless renewed. The scheduled trigger removes expired records. Published cover URLs are public while valid so Discord can fetch them. Do not upload private images.

The backend intentionally does not implement the original author's marketplace publishing or subscriptions.
