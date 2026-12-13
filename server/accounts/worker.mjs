import { covers } from './covers.mjs';
const FLOW_SECONDS = 600;
const SESSION_SECONDS = 30 * 86400;
const encoder = new TextEncoder();
const now = () => Math.floor(Date.now() / 1000);
const base64url = bytes => btoa(String.fromCharCode(...bytes)).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
const random = () => base64url(crypto.getRandomValues(new Uint8Array(32)));
const hash = async value => base64url(new Uint8Array(await crypto.subtle.digest('SHA-256', encoder.encode(value))));
const validToken = value => typeof value === 'string' && /^[A-Za-z0-9_-]{43}$/.test(value);

export function discordCosmetics(user) {
  const image = value => typeof value === 'string' && /^(a_)?[a-f0-9]{32}$/.test(value) ? value : null;
  const guild = user.primary_guild;
  const nameplate = user.collectibles?.nameplate;
  const palettes = ['crimson','berry','sky','teal','forest','bubble_gum','violet','cobalt','clover','lemon','white'];
  const enabled = guild?.identity_enabled === true && /^\d{15,22}$/.test(guild.identity_guild_id) && typeof guild.tag === 'string' && [...guild.tag].length <= 4;
  return {
    decoration_asset: image(user.avatar_decoration_data?.asset),
    public_flags: Number.isSafeInteger(user.public_flags) && user.public_flags >= 0 ? user.public_flags : 0,
    guild_id: enabled ? guild.identity_guild_id : null,
    guild_tag: enabled ? guild.tag : null,
    guild_badge: enabled ? image(guild.badge) : null,
    nameplate_palette: palettes.includes(nameplate?.palette) ? nameplate.palette : null,
  };
}

function json(body, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: {
    'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
  } });
}

function cookie(name, value, maxAge) {
  return `${name}=${value}; Path=/; Secure; HttpOnly; SameSite=Lax; Max-Age=${maxAge}`;
}

function readCookie(request, name) {
  return (request.headers.get('Cookie') || '').split(';').map(x => x.trim())
    .find(x => x.startsWith(name + '='))?.slice(name.length + 1);
}

function html(body, status = 200, headers = {}) {
  return new Response(`<!doctype html><html lang="uk"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Nowcast Fix</title><style>body{margin:0;background:#181818;color:#eee;font:17px system-ui;display:grid;place-items:center;min-height:100vh}main{max-width:420px;margin:24px;padding:32px;background:#252525;border:1px solid #454545;border-radius:20px}h1{font-size:32px}p{line-height:1.6;color:#bbb}a{display:inline-block;padding:12px 18px;border:1px solid #555;border-radius:10px;color:white;text-decoration:none}small{color:#aaa}</style><main>${body}</main></html>`, { status, headers: {
    'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store',
    'Content-Security-Policy': "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'",
    'Referrer-Policy': 'no-referrer', 'X-Content-Type-Options': 'nosniff', ...headers,
  } });
}

async function body(request) {
  if (!request.headers.get('Content-Type')?.startsWith('application/json')) throw new Error('invalid_request');
  const reader = request.body?.getReader();
  if (!reader) throw new Error('invalid_request');
  const parts = [];
  let length = 0;
  while (true) {
    const next = await reader.read();
    if (next.done) break;
    length += next.value.length;
    if (length > 2048) { await reader.cancel(); throw new Error('invalid_request'); }
    parts.push(next.value);
  }
  const bytes = new Uint8Array(length);
  let offset = 0;
  for (const part of parts) { bytes.set(part, offset); offset += part.length; }
  try { return JSON.parse(new TextDecoder().decode(bytes)); }
  catch { throw new Error('invalid_request'); }
}

async function createFlow(env, challenge = null) {
  const id = random(), pollToken = challenge ? random() : null;
  await env.DB.prepare('INSERT INTO login_flows (id, poll_hash, challenge, expires_at) VALUES (?, ?, ?, ?)')
    .bind(id, pollToken ? await hash(pollToken) : null, challenge, now() + FLOW_SECONDS).run();
  return { id, pollToken };
}

async function authorize(request, env, url) {
  if (!env.DISCORD_CLIENT_SECRET) return html('<h1>Вхід готується</h1><p>Авторизацію Discord ще не налаштовано.</p>', 503);
  const requested = url.searchParams.get('flow');
  let id;
  if (requested) {
    if (!validToken(requested)) return json({ error: 'invalid_flow' }, 400);
    const flow = await env.DB.prepare('SELECT id FROM login_flows WHERE id = ? AND expires_at > ? AND discord_id IS NULL').bind(requested, now()).first();
    if (!flow) return json({ error: 'expired_flow' }, 400);
    id = flow.id;
  } else { id = (await createFlow(env)).id; }
  const state = random(), verifier = random();
  await env.DB.prepare('UPDATE login_flows SET state_hash = ?, discord_verifier = ? WHERE id = ? AND discord_id IS NULL')
    .bind(await hash(state), verifier, id).run();
  const auth = new URL('https://discord.com/oauth2/authorize');
  auth.search = new URLSearchParams({
    client_id: env.DISCORD_CLIENT_ID, response_type: 'code', scope: 'identify', state,
    redirect_uri: env.PUBLIC_ORIGIN + '/auth/discord/callback',
    code_challenge: await hash(verifier), code_challenge_method: 'S256',
  });
  return new Response(null, { status: 302, headers: {
    Location: auth.href, 'Set-Cookie': cookie('__Host-nowcast-oauth', state, FLOW_SECONDS),
    'Cache-Control': 'no-store', 'Referrer-Policy': 'no-referrer',
  } });
}

async function callback(request, env, url) {
  const state = url.searchParams.get('state');
  if (!validToken(state) || readCookie(request, '__Host-nowcast-oauth') !== state) return json({ error: 'invalid_state' }, 400);
  const flow = await env.DB.prepare('UPDATE login_flows SET state_hash = NULL WHERE state_hash = ? AND expires_at > ? RETURNING *')
    .bind(await hash(state), now()).first();
  if (!flow) return json({ error: 'expired_flow' }, 400);
  const clear = { 'Set-Cookie': cookie('__Host-nowcast-oauth', '', 0) };
  if (url.searchParams.has('error')) return html('<h1>Вхід скасовано</h1><p>Можна повернутися до Nowcast і спробувати знову.</p>', 400, clear);
  const code = url.searchParams.get('code');
  const issuer = url.searchParams.get('iss');
  if (!code || code.length > 2048 || (issuer && issuer !== 'https://discord.com')) return json({ error: 'invalid_request' }, 400);
  const response = await fetch('https://discord.com/api/oauth2/token', {
    method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({ client_id: env.DISCORD_CLIENT_ID, client_secret: env.DISCORD_CLIENT_SECRET,
      grant_type: 'authorization_code', code, code_verifier: flow.discord_verifier,
      redirect_uri: env.PUBLIC_ORIGIN + '/auth/discord/callback' }),
    signal: AbortSignal.timeout(15000),
  });
  if (!response.ok) return html('<h1>Не вдалося увійти</h1><p>Почніть вхід знову.</p>', 502, clear);
  const token = await response.json();
  const profile = await fetch('https://discord.com/api/v10/users/@me', {
    headers: { Authorization: 'Bearer ' + token.access_token }, signal: AbortSignal.timeout(15000),
  });
  if (!profile.ok) return json({ error: 'discord_unavailable' }, 502);
  const user = await profile.json();
  if (!/^\d{15,22}$/.test(user.id) || typeof user.username !== 'string') return json({ error: 'invalid_discord_profile' }, 502);
  await env.DB.batch([
    env.DB.prepare('INSERT INTO accounts (discord_id, username, avatar, updated_at) VALUES (?, ?, ?, ?) ON CONFLICT(discord_id) DO UPDATE SET username = excluded.username, avatar = excluded.avatar, updated_at = excluded.updated_at')
      .bind(user.id, user.username, user.avatar || null, now()),
    env.DB.prepare('INSERT INTO discord_profiles (discord_id, global_name, banner, accent_color) VALUES (?, ?, ?, ?) ON CONFLICT(discord_id) DO UPDATE SET global_name = excluded.global_name, banner = excluded.banner, accent_color = excluded.accent_color')
      .bind(user.id, typeof user.global_name === 'string' ? user.global_name : null,
        typeof user.banner === 'string' && /^(a_)?[a-f0-9]{32}$/.test(user.banner) ? user.banner : null,
        Number.isInteger(user.accent_color) && user.accent_color >= 0 && user.accent_color <= 0xffffff ? user.accent_color : null),
    env.DB.prepare('INSERT INTO discord_cosmetics (discord_id, data_json) VALUES (?, ?) ON CONFLICT(discord_id) DO UPDATE SET data_json = excluded.data_json')
      .bind(user.id, JSON.stringify(discordCosmetics(user))),
    env.DB.prepare('UPDATE login_flows SET discord_id = ?, discord_verifier = NULL WHERE id = ?').bind(user.id, flow.id),
  ]);
  if (flow.challenge) return html('<h1>Discord підключено</h1><p>Можна повернутися до програми Nowcast.</p>', 200, clear);
  const session = await redeem(env, flow.id);
  const result = html('<h1>Ви увійшли в Nowcast</h1><p>Discord-акаунт підключено.</p><a href="/api/me">Мій акаунт</a>', 200);
  result.headers.append('Set-Cookie', cookie('__Host-nowcast-oauth', '', 0));
  result.headers.append('Set-Cookie', cookie('__Host-nowcast-session', session.token, SESSION_SECONDS));
  return result;
}

async function redeem(env, id) {
  const token = random(), digest = await hash(token);
  const results = await env.DB.batch([
    env.DB.prepare('INSERT INTO sessions (token_hash, flow_id, discord_id, expires_at) SELECT ?, id, discord_id, ? FROM login_flows WHERE id = ? AND discord_id IS NOT NULL AND expires_at > ? ON CONFLICT(flow_id) DO NOTHING RETURNING discord_id')
      .bind(digest, now() + SESSION_SECONDS, id, now()),
    env.DB.prepare('DELETE FROM login_flows WHERE id = ? AND discord_id IS NOT NULL').bind(id),
  ]);
  return results[0].results.length ? { token, expires_in: SESSION_SECONDS } : null;
}

export default {
  async fetch(request, env) {
    try {
      const url = new URL(request.url);
      if (url.origin !== env.PUBLIC_ORIGIN) return json({ error: 'invalid_origin' }, 400);
      const origin = request.headers.get('Origin');
      if (request.method === 'POST' && origin && origin !== env.PUBLIC_ORIGIN) return json({ error: 'invalid_origin' }, 403);
      if (request.method === 'GET' && url.pathname === '/health') return json({ ok: true, discord_configured: !!env.DISCORD_CLIENT_SECRET });
      if (url.pathname.startsWith('/covers/')) return await covers(request,env,url);
      if (request.method === 'GET' && url.pathname === '/') return html('<h1>Nowcast Fix</h1><p>Підключіть Discord, щоб увійти до свого акаунта.</p><a href="/auth/discord">Увійти через Discord</a>');
      if (request.method === 'GET' && url.pathname === '/auth/discord') return await authorize(request, env, url);
      if (request.method === 'GET' && url.pathname === '/auth/discord/callback') return await callback(request, env, url);
      if (request.method === 'POST' && url.pathname === '/desktop/start') {
        const data = await body(request);
        if (!validToken(data.challenge)) return json({ error: 'invalid_challenge' }, 400);
        const flow = await createFlow(env, data.challenge);
        return json({ flow_id: flow.id, poll_token: flow.pollToken, expires_in: FLOW_SECONDS,
          login_url: env.PUBLIC_ORIGIN + '/auth/discord?flow=' + flow.id });
      }
      if (request.method === 'POST' && url.pathname === '/desktop/poll') {
        const data = await body(request);
        if (![data.flow_id, data.poll_token, data.verifier].every(validToken)) return json({ error: 'invalid_request' }, 400);
        const flow = await env.DB.prepare('SELECT * FROM login_flows WHERE id = ? AND expires_at > ?').bind(data.flow_id, now()).first();
        if (!flow || flow.poll_hash !== await hash(data.poll_token) || flow.challenge !== await hash(data.verifier)) return json({ error: 'invalid_flow' }, 400);
        if (!flow.discord_id) return json({ status: 'pending' }, 202);
        const session = await redeem(env, flow.id);
        return session ? json(session) : json({ error: 'flow_consumed' }, 409);
      }
      if ((request.method === 'GET' && url.pathname === '/api/me') || (request.method === 'POST' && url.pathname === '/logout')) {
        const token = request.headers.get('Authorization')?.replace(/^Bearer /, '') || readCookie(request, '__Host-nowcast-session');
        if (!validToken(token)) return json({ error: 'unauthorized' }, 401);
        const digest = await hash(token);
        if (url.pathname === '/logout') {
          await env.DB.prepare('DELETE FROM sessions WHERE token_hash = ?').bind(digest).run();
          const response = json({ ok: true });
          response.headers.append('Set-Cookie', cookie('__Host-nowcast-session', '', 0));
          return response;
        }
        const account = await env.DB.prepare('SELECT a.discord_id, a.username, a.avatar, p.global_name, p.banner, p.accent_color, c.data_json AS cosmetics_json FROM accounts a JOIN sessions s ON s.discord_id = a.discord_id LEFT JOIN discord_profiles p ON p.discord_id = a.discord_id LEFT JOIN discord_cosmetics c ON c.discord_id = a.discord_id WHERE s.token_hash = ? AND s.expires_at > ?').bind(digest, now()).first();
        if (account) {
          account.cosmetics = JSON.parse(account.cosmetics_json || '{}');
          delete account.cosmetics_json;
        }
        return account ? json(account) : json({ error: 'unauthorized' }, 401);
      }
      return json({ error: 'not_found' }, 404);
    } catch (error) {
      if (error.message === 'invalid_request') return json({ error: 'invalid_request' }, 400);
      console.error('Account request failed', error.name);
      return json({ error: 'service_unavailable' }, 503);
    }
  },
  async scheduled(event, env) {
    await env.DB.batch([
      env.DB.prepare('DELETE FROM login_flows WHERE expires_at <= ?').bind(now()),
      env.DB.prepare('DELETE FROM sessions WHERE expires_at <= ?').bind(now()),
      env.DB.prepare('DELETE FROM cover_chunks WHERE id IN (SELECT id FROM cover_objects WHERE expires_at <= ?)').bind(now()),
      env.DB.prepare('DELETE FROM cover_objects WHERE expires_at <= ?').bind(now()),
    ]);
  },
};
