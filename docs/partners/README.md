# V2pn for providers

[По-русски](README.ru.md)

V2pn is a free VPN client for Windows and macOS. Your subscription link works in it as it is. If you want your people to have a tab of your own, with your logo and colours, fill in one form on [v2pn.angleford.co](https://v2pn.angleford.co/providers/): the partner is published at once, and V2pn's server signs and hands it out. You need no keys, no hosting and no separate build of V2pn.

Someone who came from you sees two tabs in the title bar, as in a browser: **V2pn** and yours, with your mark and name. Your tab has your colour, a card with the plan, your buttons and only your servers. The V2pn tab stays plain V2pn: all of the person's servers, yours included, and nothing from a provider. The connection, the settings and the protection state always belong to V2pn.

## Do nothing

No sign-up: the person pastes your link, and V2pn reads it and the headers you already send for other clients. There is no tab; it is an ordinary subscription.

### Subscription headers

| Header | What V2pn does |
| --- | --- |
| `profile-title` | the subscription's name; send Cyrillic as `base64:<UTF-8 in base64>` |
| `subscription-userinfo` | traffic and term |
| `profile-update-interval` | how often to update the subscription |
| `support-url`, `profile-web-page-url` | the "Support" and "Renew" links |
| `announce`, `announce-url` | an announcement and a "More" button under it |

Header names are case-insensitive. V2pn takes only `https:` and `tg:` links.

### Headers of other apps

The Happ, INCY and v2RayTun headers work too, so a panel set up for them needs no changes.

| Header | What V2pn does |
| --- | --- |
| `sub-info-text`, `sub-info-color`, `sub-info-button-text`, `sub-info-button-link` (Happ) | a banner on the subscription: text up to 200 characters, button up to 25. `red`, `blue`, `green` pick a colour of V2pn's palette, anything else is blue. `sub-info-text: 0` removes the banner |
| `banner-text`, `banner-button-text`, `banner-button-url`, `banner-url`, `premium-url` (INCY) | the same banner when there is no Happ banner |
| `sub-expire`, `sub-expire-button-link` (Happ); `expiry-banner-text`, `expiry-banner-button-text`, `expiry-banner-button-url`, `expiry-banner-url` (INCY) | a renewal reminder: 3 days before the term ends and after. `sub-expire: 0` turns it off |
| `subscription-autoconnect: 1`, `subscription-autoconnect-type: lastused`, `lowestdelay` or `random` | connecting when V2pn starts; the person can turn it off |
| `subscriptions-sort-type` (Happ), `sort-order` (INCY) | the order of servers: by ping, by name or as you send them |
| `subscription-ping-onopen-enabled: 1` | testing the subscription's servers at start |
| `update-always: true` (v2RayTun), `subscription-auto-update-open-enable: 1` (Happ) | updating this subscription at start |
| `new-url`, `new-domain` | moving the subscription to another of your domains; only for people who came from you, and only in HTTP headers |
| `hide-settings`, `hide-url` | locked settings; only with the special right "Hide server addresses" |
| `ping-type`, `check-url-via-proxy` | kept, not applied yet |

V2pn also reads `#key: value` lines at the start of a subscription that lists links, as Happ and INCY do. A header wins over the same line. `new-url`, `new-domain`, the INCY banners and `v2pn-account-token` work only as headers.

What V2pn never takes from headers: routes, fragmentation, noise and other settings that change the way traffic goes, and colour profiles and settings of other apps.

**User-Agent.** V2pn downloads a subscription with `v2rayN/8.0.1 V2pn/1.7.1` (the v2rayN it is built on, then its own version): panels pick the format by v2rayN's agent, and V2pn reads the same formats. If the person set their own User-Agent for the subscription, that one goes.

**Device limit.** With every download V2pn sends the headers panels count devices by (Remnawave's HWID limit, as Happ and INCY do): `x-hwid`, `x-device-os`, `x-ver-os` and `x-device-model`. The id is a hash of the computer's own id under a salt only V2pn uses, so a reinstall does not take another slot and the id is not the one other apps send. When the plan's limit is reached, V2pn says so and where to free a slot. An `x-hwid` header the person set on the subscription goes instead.

**A whole config.** If a subscription sends a whole Xray, sing-box or Clash config, V2pn runs it after a filter. Servers, routing between them, DNS and balancing stay. The core's API, log files, file paths, TUN and ports not on `127.0.0.1` go. Server links are simpler.

**A Remnawave response rule.** Put it above the rules for `v2rayN`: rules are checked top to bottom.

```json
{
  "name": "V2pn",
  "enabled": true,
  "operator": "AND",
  "conditions": [
    { "headerName": "user-agent", "operator": "CONTAINS", "value": "v2pn", "caseSensitive": false }
  ],
  "responseType": "XRAY_BASE64",
  "responseModifications": {
    "applyHeadersToEnd": true,
    "headers": [
      { "key": "sub-info-color", "value": "green" },
      { "key": "sub-expire", "value": "1" },
      { "key": "subscription-autoconnect", "value": "1" },
      { "key": "subscription-autoconnect-type", "value": "lowestdelay" },
      { "key": "subscriptions-sort-type", "value": "ping" }
    ]
  }
}
```

**Add links.** `v2pn://add?url=<URL-encoded link>&name=<name>` opens V2pn, which asks whether to add the subscription. V2pn also understands Happ (`happ://add/…`), v2RayTun (`v2raytun://import/…`) and Hiddify (`hiddify://import/…`) links. Such a link adds an ordinary subscription, with no tab.

## Make a partner

1. On [v2pn.angleford.co/providers/login/](https://v2pn.angleford.co/providers/login/) pick a login and a password and press «Создать аккаунт» (create an account). A login is 3 to 32 Latin letters, digits and `. _ -`; a password is at least 8 characters. No email, no Telegram. There is no recovery by email: a V2pn moderator resets a forgotten password.
2. «Мой партнёр» (my partner) opens: one form, with a live V2pn window showing your tab on the right. The fields are in the next section.
3. Prove that the subscription's domain is yours. Under the link the form shows a DNS TXT record: the name `_v2pn.<subscription domain>`, the value `v2pn-verify=<code>`; each account has its own code. Instead of the record you can put a file `https://<subscription domain>/.well-known/v2pn-verify.txt` with that code on the site (V2pn's server follows no redirects). Press «Проверить» (check).
4. Press «Опубликовать» (publish). V2pn's server checks the subscription link the way V2pn will open it: the address must be public, the answer must fit in 8 seconds and 2 MB. The server reads the headers, counts the servers by protocol and opens a connection to five of them. It takes the subscription's domain from the link itself. If the check fails, the form says what to fix and nothing is published. If the domain is not proved yet, the partner is saved and waits: add the record, press «Проверить», and it goes out at once.
5. Once published, the partner works at once: your page, the link for your bot and the tab for your people. A moderator can take the partner down later, for example after complaints, and bring it back.

Moving to another subscription domain works the same way: first the record for the new domain and «Проверить», then the new link and «Сохранить» (save). Until the new domain is proved, the partner stays on the old one. Partners published before domain proof work as before; the form only asks for the record. If a record is not an option, write to a moderator: a moderator can mark the domain proved.

The server makes the page's address `/p/<id>/` from the name at the first publication (Cyrillic spelled out in Latin) and never changes it. One domain, one partner: the form does not take a link on a domain another partner already has.

## The form

- **Name**: up to 40 characters, without "V2pn".
- **Subscription link**: a working subscription, https. Only you see it; moderators do not, and it never reaches the logs. While you paste it, the server checks it and says under the field which domain it found and how many servers answer.
- **Logo**: the square mark for the tab and the plan card. PNG or JPG: the page crops it to a square and makes a PNG itself. Without a picture V2pn draws a mark from the first letter.
- **Brand colours**: one to three. The first is the Connect button, links and the subscription card.
- **Background**: the world map in your colours ("Accent"), a gradient of the brand colours, or a picture. A gradient or a picture gives the tab the "Scene": your background instead of the map, with the plan large on it. One colour is enough for a gradient; V2pn adds a second.
- **Layout**: V2pn's usual one (the sidebar and the main screen) or «Наклейки» (stickers): a sticker-book screen over the whole window, always in night colours.
- **Support** and **Payment**: links for the "Support" and "Renew" buttons when the subscription headers have none. `t.me/…` works without `https://`. A link leads to Telegram or to your site: the subscription's domain, its parent domain and the names under them. For a subscription on `sub.example.com`, `example.com`, `lk.example.com` and `sub.example.com` all do. Shared zones such as `co.uk`, `com.ru` or `workers.dev` never count as a parent domain.
- **Special rights**: below, in their own section.

| Picture | Size |
| --- | --- |
| logo (mark) | a square, 64–512 px; the page shrinks a bigger one |
| background picture | at least 640 px a side, at most 3:1, up to 1 MB as PNG; the page shrinks a bigger one |

V2pn works out every other colour itself: text reads at 4.5:1 or better, buttons and fields at 3:1. A colour that could pass for the green "Protected", the amber "Attention" or the red "Not protected" is turned away from it, and the form says what becomes what. If the text of your page `/p/<id>/` would not read, nothing can be published.

«Опубликовать» (later «Сохранить», save) rebuilds and signs the list of partners and your pack at once and updates your page. V2pn on your people's computers sees the change at its next start or within six hours.

## Share

Your page is `https://v2pn.angleford.co/p/<id>/`. With no subscription in the address it is a download page: V2pn for Windows and macOS, your colours and logo, the strong button for the visitor's system.

For your bot, site or email, the same page with the person's subscription after `#sub=`:

```
https://v2pn.angleford.co/p/<id>/#sub=<the subscription link, URL-encoded>
```

The page then shows "Open in V2pn". It opens `v2pn://add?url=…&partner=<id>&name=…`: V2pn adds the subscription and, as its domain is yours, opens your tab. If V2pn is not installed yet, the person downloads it on the same page, installs it and presses the button again. If they already have the subscription, the button just opens your tab.

A `v2pn://` link cannot go into a Telegram button: bot buttons open only `https://` and `tg://`. That is why the button leads to the page.

Telegram Bot API, `sendMessage` with a button:

```json
{
  "chat_id": 123456789,
  "text": "Your subscription is ready. Press the button on your computer.",
  "reply_markup": {
    "inline_keyboard": [[
      { "text": "Connect in V2pn", "url": "https://v2pn.angleford.co/p/kestrel/#sub=https%3A%2F%2Fsub.kestrel.example%2Fs%2FAbC123" }
    ]]
  }
}
```

The address in your bot's code:

```js
const url = 'https://v2pn.angleford.co/p/kestrel/#sub=' + encodeURIComponent(subscriptionUrl);
```

```python
from urllib.parse import quote
url = "https://v2pn.angleford.co/p/kestrel/#sub=" + quote(subscription_url, safe="")
```

The button for your own site or account page: one link, no scripts and no pictures. Your site puts the person's subscription, URL-encoded, in place of `SUBSCRIPTION_LINK`:

```html
<a href="https://v2pn.angleford.co/p/kestrel/#sub=SUBSCRIPTION_LINK" style="display:inline-flex;align-items:center;justify-content:center;gap:11px;height:54px;padding:0 24px;border-radius:12px;background:#111113;color:#fff;font:600 16px/1 system-ui,-apple-system,'Segoe UI',sans-serif;text-decoration:none"><svg width="17" height="18" viewBox="0 0 104 112" aria-hidden="true"><path fill="#FF3D1F" d="M0,0 L32,0 L32,40 L72,0 L104,0 L104,32 L85.255,32 L64,53.255 L64,112 L32,112 L32,72 L0,40 Z"/></svg>Connect with V2pn</a>
```

**Why after the hash.** A browser never sends the part of an address after `#` to the server, nor puts it in the Referer. V2pn's server sees only a request for `/p/kestrel/`; the page's script reads the subscription in the person's browser. It is the person's own link: whoever they forward it to gets the subscription too, as with a plain link.

Once published, «Мой партнёр» shows your address with a copy button and ready examples of the button for a bot and for a site.

## A tab with screens of its own

A provider can have a tab with nothing of V2pn in it but the window's title bar: its own screens, menu, colours, words and buttons. It is described as data in the `tab` field of `partner.json` (the schema: `partner.schema.json`) and made of ready blocks: connection, servers, map, speed, usage, tariffs, devices, news, help and others. It cannot hold code, markup or an address to load anything from: V2pn and the server refuse the whole file and name the place of the mistake.

You make it yourself, without code: press «Собрать вкладку» (build a tab) in «Мой партнёр». The editor (in Russian) offers ready templates with your name and colour already in them and shows V2pn's window beside them as a person will see it: with your servers, in several sizes and in different moments, for example when the term is over. The draft saves itself and nobody else sees it. «Опубликовать» (publish) sends the tab out at once: new people install it with the button, and those who have it get the new version at V2pn's next start.

Good to know: up to 6 screens with up to 16 blocks each, up to 8 pictures with the logos, 5 MB for the whole tab. Links lead only to your subscription's domain (and its subdomains) or to Telegram. Give a payment link and a reserve address: when the term is over the VPN does not work, and your site may not open.

- **ASCII drawings.** The block "ASCII-рисунок" draws a picture with ordinary characters: type it, or make it from a picture of your own in the editor. Its coloured places light up when the VPN is on. A drawing can also have a current running along its lines, or fly off through the window when the person opens your chat. The graphs of speed and ping have an ASCII look too, and one more, with large digits over the graph.
- **Looks that live.** The connection can be a switch on a wall that the person pulls. The map can be a globe that turns and takes a press on a country. The server list can have a button that asks all the servers at once and connects to the first that answers. The check can be a chain from the computer to a site that shows where it is torn.
- **The light.** "Вид" (look) has a second set of colours, for the time the VPN is off: when it comes on, the light spreads over the tab from the switch. There too: words that change as a cipher being broken.
- **A code for a phone.** The block "QR-код" shows the person's own subscription as a QR code. V2pn puts the link in, your tab never holds it; the code is hidden until the person presses the button and hides again in a minute. A subscription whose link or settings you closed gives no code.
- **Which V2pn.** All of this takes V2pn 1.10.0 or newer. In 1.9.0 the tab opens without the drawings and the code, with the usual looks and one set of colours.
- **Installation.** The tab is installed separately, by the same button. The page `/p/<id>/` shows two steps: download V2pn, open the tab. V2pn checks the provider against its signed list, says how much will be downloaded, how many screens there are, what the tab can and cannot do, and downloads it only after the person agrees.
- **No subscription.** The button works without `#sub=` too: the tab is installed empty, and the person signs in or pastes a link in it.
- **Someone else's subscription.** If the subscription is not on your domains, V2pn does not install the tab under your name.
- **The servers** of your subscription live in your tab, not in V2pn's general list.
- **A new version** is downloaded by itself and takes its place at V2pn's next start. The tab's menu has "Check for a new version".
- **Removal.** Only the person removes the tab, from its menu. The subscription can stay: it moves to V2pn's general list.
- **Size:** up to 5 MB with its pictures. A picture is up to 1 MB; the mark shown in the question is up to 128 KB.

## Sign-in by code

The special right "API". The person copies nothing. In V2pn they pick "Sign in with a provider" in the + menu, or "I have a subscription from a provider" at first start, see six digits and a QR code, and confirm in your bot. V2pn gets the person's own link, adds the subscription, updates it, selects its first server and opens your tab. The person connects themselves.

You need the API address in the form's special rights (https, on the subscription's domain), "Sign-in by code" turned on, and a moderator's approval. Below, `<api>` is that address with a `/` at the end.

### POST `<api>login/start`

V2pn sends it when the person opens the sign-in and on "New code". Headers `Content-Type: application/json; charset=utf-8` and `User-Agent: V2pn/<version>`. Body:

```json
{ "device": "Windows · DESKTOP-7Q2", "app": "V2pn 1.3.0" }
```

`device` is the system and the computer's name, up to 60 characters: your bot says by it who asks to sign in.

The answer is `200` and JSON up to 64 KB:

```json
{ "code": "482913", "token": "q7Vd0yXk3m9TzL2bWn8sHf4cRj6pAe1u", "url": "https://t.me/kestrel_bot?start=v2pn-482913", "expires": 600 }
```

| Field | |
| --- | --- |
| `code` | exactly six digits; not repeated among your codes that have not expired |
| `token` | 32–256 of `A–Z a–z 0–9 - _ . ~`; V2pn asks about the sign-in with it. The person never sees it |
| `url` | optional: the link for the QR code and "Open the bot", https on `t.me` or on your domains, up to 512 characters. Without it V2pn shows only the digits |
| `expires` | how many seconds the code lives, an integer; 600 when missing. V2pn keeps it between 60 and 1800 and counts from the answer |

Any other status, not JSON, or a wrong `code` or `token`: V2pn says the provider does not answer and offers to try again.

### GET `<api>login/poll?token=<token>`

Every 2 seconds while the sign-in is open and the code has not expired. The answer is `200` and JSON:

```json
{ "state": "waiting" }
```
```json
{ "state": "done", "subscription": "https://sub.kestrel.example/s/AbC123", "name": "Kestrel" }
```
```json
{ "state": "expired" }
```

- `waiting`: the person has not confirmed yet. A state V2pn does not know counts as `waiting` too.
- `done`: confirmed. `subscription` is https, up to 2048 characters, no spaces, no user name or password in it, on your subscription's domain; V2pn takes no other link and shows an error. `name` is optional, up to 40 characters.
- `expired` or status `404`: the code ran out, you do not know it, or the person pressed "Not me" in the bot. V2pn offers a new code.
- JSON without `state`: an error; the sign-in stops.
- No answer, or a status other than `200` and `404`: V2pn keeps waiting; after five such answers in a row (about 10 seconds) the sign-in stops with an error.

A token gets one `done`. After it V2pn asks no more; forget the token.

### Time limits and the network

- For each request V2pn waits 10 seconds for the connection and 25 for the answer.
- V2pn follows no redirects for `login/start` or `login/poll`: the token is in the address and must not travel to another host.
- If your site does not open directly (it is blocked where the person is), V2pn asks again through the VPN when it is connected, and keeps asking that way.

### In the bot

1. From the QR code the person comes with `/start v2pn-<code>`, for example `/start v2pn-482913`. Take six digits typed by hand too.
2. Say who asks to sign in: "Sign in to V2pn on Windows · DESKTOP-7Q2? Confirm only if this code is on your screen right now." Buttons "Sign in" and "Not me".
3. After "Sign in", give `login/poll` this person's own permanent link, not a shared one. After "Not me", `expired`.

### Security

- Tie a code to the first Telegram account that sent it. Refuse a second account with the same code.
- Limit `login/start` per address, `login/poll` per token, and how many codes one account may try, per account. Otherwise six digits can be guessed.
- Codes and tokens are short-lived and work once.
- `device` is written by software on the person's computer. Escape it in the bot's message (Telegram HTML or Markdown) and use it for nothing but the caption.

The form's «Проверить API» (check the API) button calls your `login/start` once with `device: "V2pn Hub · проверка"` and `login/poll` once. It expects `waiting`, not `404` and not `done`. The check's code simply expires. Configra's bot is a working example.

## What V2pn never does

- Sends you or V2pn's server nothing about the person: not their traffic, other subscriptions or V2pn's measurements. Your server gets the subscription request and, with the "API" right, calls to your API. The one exception is `login/start`: the system and the computer's name, when the person opened the sign-in themselves.
- Shows your tab to someone who only pasted your link. The V2pn tab has nothing from a provider.
- Takes from headers anything that changes the way traffic goes.
- Gives a provider the protection state, the connect button, the layout or the font.
- Locks the person out of the essentials, even with hidden addresses: connecting and disconnecting, picking any of your servers, deleting the subscription, going to the V2pn tab, adding their own servers and routes, the kill switch, V2pn's updates.
- Connects by itself after a sign-in by code.
- Follows redirects with a token or sends a token to another domain.
- Holds the person: if you leave or your term ends, the tab closes with a note and the servers work as an ordinary subscription.

## Special rights

Everything above is published at once. These rights change how V2pn works for your people, so a moderator approves them first. Tick the ones you need under «Особые права» (special rights) and press «Сохранить»: the rest of the partner works meanwhile, and the form shows what waits for a moderator, what is approved and what was refused, with the reason.

| Right | What it gives |
| --- | --- |
| Your own routing rules | which sites go through the VPN, which go direct or are blocked (below) |
| Hide server addresses | the person sees server names only (`hide-settings`, `hide-url`) |
| Your own buttons | up to four buttons in the tab |
| API: account data and sign-in by code | plan, devices, server state and sign-in by a code from your bot |

An approval covers what the moderator saw. Change a right's content and it waits again, while your people keep the version approved before. Unticking a right takes it out of the pack. Transport (`transport.json`) and extra servers (`core.json`) cannot be asked for in the form: the owner of V2pn reads those by hand (the last section).

### Your own routing rules

One rule a line: sites or addresses separated by commas, an arrow, and where they go: `proxy` (through the VPN), `direct` or `block`. The line `default → direct` sends everything else direct (without it, the rest goes through the VPN). Lines starting with `#` are comments.

```
domain:ru, geoip:ru → direct
domain:youtube.com, domain:openai.com → proxy
default → proxy
```

Up to 50 rules and 2000 entries, no regular expressions. `block` cannot close a whole country, a zone, the local network or a network wider than /16. The rules are checked as V2pn reads them; a mistake shows under the field.

### API

With the "API" right, with `<api>` on your domain. An answer is `200` and JSON up to 64 KB; V2pn takes anything else as no answer. Every field is optional. The token is the subscription header `v2pn-account-token`: one per person, up to 200 of `A–Z a–z 0–9 - _ . ~`. V2pn sends it as `Authorization: Bearer <token>` and follows no redirects with it. If your site does not open directly, V2pn asks again through the VPN.

`GET <api>account` with the token: when your tab opens and every 30 minutes while it is open.

```json
{ "plan": "Personal", "status": "ACTIVE", "servers": { "healthy": 11, "total": 14 }, "devices": { "count": 2, "limit": 5 }, "until": "2027-01-31", "note": "Planned works on Sunday night." }
```

`GET <api>status` without the token, every 15 minutes:

```json
{ "incidents": [ { "title": "Germany is down", "text": "Fixing it.", "severity": "major" } ] }
```

With buttons V2pn also asks, with the token:

- `GET <api>servers`, at most every 30 minutes: `{ "servers": [ { "name": "🇩🇪 Germany 2", "group": "Main", "country": "DE", "purpose": ["youtube"], "load": 31, "healthy": true } ] }`. A server is found by its exact name or by `host`; `city`, `priority`, `hidden` and `note` are there too.
- `GET <api>recommend?purpose=youtube`, on a "Server for a task" button: `{ "servers": ["🇳🇱 Netherlands", "🇩🇪 Germany 2"] }`, best first.
- `GET <api>card?id=<button id>`, on a "Card with data" button: `{ "title": "Family plan", "text": "5 devices, unlimited traffic." }`, a title up to 60 characters, text up to 600.

Send only numbers and names, no server addresses or credentials.

### Buttons

A button is a label up to 24 characters, one of V2pn's icons and an action from the list. A provider has no logic of its own in the app.

| Action | What V2pn does |
| --- | --- |
| `connect.best` | connects to the best server: `ping` the lowest delay, `stable` the most answers over the last 10 checks, `load` the lowest load from `servers` |
| `connect.recommend` | asks `recommend` with a purpose (`youtube`, `games`, `mobile`, `whitelist`, `streaming`, `ai`, `torrents`) and connects to the first server that answers; without the API's answer, to the fastest server with that purpose |
| `connect.server`, `connect.group` | to a server by name or address; to the fastest in a group |
| `open.cabinet`, `open.renew`, `open.support` | the links from the subscription headers, else from the look |
| `open.link` | https on your domains or `t.me`, or `tg:` |
| `subscription.update` | updates the subscription |
| `check.services` | checks whether YouTube, Telegram and ChatGPT open |
| `info.card` | shows the card from `card` |

Icons: `bolt`, `shield`, `play`, `game`, `card`, `chat`, `globe`, `star`, `refresh`, `check`, `info`, `gift`.

### Hidden addresses

With them V2pn shows no addresses, ports or keys of your servers, lets no one share a server, show its QR code, export a config or change the subscription's link, and leaves those servers out of backups. The person sees that you locked the settings. Turn it on with the special right "Hide server addresses" or with the header `hide-settings: 1`; `hide-url: 1` hides the link itself too. The protection is not absolute: the core's config is on disk. The aim is that addresses cannot be forwarded in two clicks.

## Questions

**Do my people need a separate build of V2pn?** No. Everyone installs the same V2pn; the tab comes from the page's button or a sign-in by code.

**Someone already added my link by hand. How do they get the tab?** Let them press the bot's button. V2pn says the subscription is already there and opens your tab.

**When does the tab go?** When the person deletes your last subscription or a moderator takes the partner down. V2pn checks at start and every hour.

**How fast do look changes arrive?** After publication: at V2pn's next start or within six hours. A pack that did not change is not downloaded again.

**What if v2pn.angleford.co does not open?** V2pn works with the last list of providers and your pack it got, and takes the new ones when the site opens again. Servers work either way.

**I used to hand out a V2pn build with my marker. What about it?** Those copies keep your tab: at the first start of the new version V2pn moves the marker into its settings and deletes the file. There are no new builds or install commands for a provider any more; hand out the button.

**Does V2pn's server see my people's links?** No: in the button the subscription is after `#` and never reaches the server. The server sees only your own link from the form, and not even moderators see that.

**How do I change the name or the domain?** In «Мой партнёр»: the name changes at once, the domain together with the subscription link. The page's address `/p/<id>/` stays.

**I forgot my password.** Write to a V2pn moderator: they reset it and pass you the new one.

## The owner's path: the root signature

Only for partners that need transport (`transport.json`) or extra servers (`core.json`); your own routes can now be asked for in the form. These files change the way traffic goes, so the owner of V2pn reads each one by hand, and V2pn takes them only from a list signed with the root key on the owner's computer, not with the site's key.

- The partner lives in `partners/<id>/` of the V2pn repository: `listing.json` (id, name, domains, grants, term, contact), `partner.json` ([JSON schema](partner.schema.json)), pictures and the reviewed files. The three files' formats are in the schema, under `$defs`.
- `dotnet run tools/partner.cs -- review partners/<id>` says in plain words what each file does; `dotnet run tools/partner-check.cs -- partners/<id>` checks the folder the way V2pn will read it.
- `dotnet run tools/partner.cs -- publish` signs `partner-index.json` with the root key, and it goes out with V2pn's release on GitHub. Its `reviewed` field holds the SHA-256 of each reviewed file: V2pn does not use a changed file until the owner reviews it again.
- V2pn merges this list with the site's. When an id is in both, the site's list wins, so such a partner must not be on the site.
