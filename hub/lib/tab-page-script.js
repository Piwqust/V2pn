(() => {
  // The page of a provider with a tab of its own (tab-page.mjs). Nothing here talks to a server: the subscription stands
  // after "#", which a browser never sends, and goes straight into V2pn's link.
  const data = JSON.parse(document.getElementById("page-data").textContent);
  const $ = id => document.getElementById(id);
  const ua = navigator.userAgent || "";
  const platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || "";
  // An iPad asks for the desktop site and says "Macintosh"; its touch screen gives it away.
  const phone = /Android|iPhone|iPad|iPod|Mobile|Windows Phone/i.test(ua) || (/Mac/i.test(platform) && navigator.maxTouchPoints > 1);
  const os = /Mac/i.test(platform) || /Mac OS X/i.test(ua) ? "mac" : "win";
  document.body.classList.add(phone ? "is-phone" : "is-pc", "os-" + os);

  // Whether this browser has downloaded V2pn from here: the person comes back to the second step.
  const KEY = "v2pn-got";
  const remembered = () => { try { return sessionStorage.getItem(KEY) === "1"; } catch { return false; } };
  const remember = () => { try { sessionStorage.setItem(KEY, "1"); } catch { /* a private window: the step stays first */ } };

  /** The subscription after "#sub=": "none", "bad" (cut off, or not on the provider's domains) or its address. */
  function readSub(hash) {
    if (!hash || hash === "#") return "none";
    const m = /^#sub=(.+)$/.exec(hash);
    if (!m) return "bad";
    let value = m[1];
    try { if (/%[0-9A-Fa-f]{2}/.test(value)) value = decodeURIComponent(value); } catch { return "bad"; }
    if (value.length > 2048 || /\s/.test(value)) return "bad";
    try {
      const u = new URL(value);
      if (u.protocol !== "https:" || !u.hostname || u.username || u.password) return "bad";
      const host = u.hostname.replace(/\.$/, "").toLowerCase();
      return data.domains.some(d => d.startsWith("*.") ? host.endsWith("." + d.slice(2)) : host === d) ? value : "bad";
    } catch { return "bad"; }
  }

  // A logo that is cut out gets the ground V2pn puts under it: a white glyph on a pale page would not be seen.
  const mark = document.querySelector("img.mark");
  if (mark) mark.decode().then(() => {
    const canvas = document.createElement("canvas"), w = canvas.width = mark.naturalWidth, h = canvas.height = mark.naturalHeight;
    const g = canvas.getContext("2d");
    g.drawImage(mark, 0, 0);
    const px = g.getImageData(0, 0, w, h).data;
    if ([0, w - 1, (h - 1) * w, h * w - 1].some(i => px[i * 4 + 3] > 24)) return;
    let sum = 0, n = 0;
    for (let i = 0; i < px.length; i += 4) if (px[i + 3] > 128) { sum += (px[i] + px[i + 1] + px[i + 2]) / 765; n++; }
    const tile = !n ? null : sum / n > 0.55 ? "#18181B" : sum / n < 0.45 ? "#F2F2F4" : null;
    if (tile) Object.assign(mark.style, { background: tile, padding: "5px", objectFit: "contain" });
  }).catch(() => { /* the page is the same without it */ });

  let lang = new URLSearchParams(location.search).get("lang") === "en" ? "en" : "ru";
  let arm = false;
  const T = () => data.text[lang];

  function show() {
    const sub = readSub(location.hash);
    const has = sub !== "none" && sub !== "bad";
    const got = remembered();
    const t = T();
    document.documentElement.lang = lang;
    document.title = t.title;
    document.querySelectorAll("[data-t]").forEach(el => { el.textContent = t[el.dataset.t]; });
    document.querySelectorAll("[data-lang]").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.lang === lang)));
    $("open").href = "v2pn://add?" + (has ? "url=" + encodeURIComponent(sub) + "&" : "") + "partner=" + encodeURIComponent(data.id) + "&name=" + encodeURIComponent(data.name);
    $("step-2-text").textContent = has ? t.openSub : t.openAlone;
    $("bad").hidden = sub !== "bad";
    $("personal").hidden = !has;
    $("step-1").classList.toggle("done", got);
    $("step-2").classList.toggle("now", got);
    $("step-1-text").textContent = got ? (os === "mac" ? t.gotMac : t.gotWin) : t.free;
    $("get").textContent = os === "mac" ? t.getMac : t.getWin;
    $("get-link").href = os === "mac" ? "/r/macos-arm64" : arm ? "/r/windows-arm64" : "/r/windows-x64";
    const other = $("other");
    other.textContent = os === "mac" ? t.macIntel : arm ? t.winX64 : t.winArm;
    other.href = os === "mac" ? "/r/macos-x64" : arm ? "/r/windows-x64" : "/r/windows-arm64";
    const elsewhere = $("elsewhere");
    elsewhere.textContent = os === "mac" ? t.getWin : t.getMac;
    elsewhere.href = os === "mac" ? "/r/windows-x64" : "/r/macos-arm64";
  }

  document.querySelectorAll("[data-get]").forEach(a => a.addEventListener("click", () => {
    remember();
    // After the browser has taken the click: a link that changes under it would download something else.
    setTimeout(show, 300);
  }));
  // A browser does not say whether anything answered the link: the hint is there for who waits in vain.
  $("open").addEventListener("click", () => setTimeout(() => { $("silent").hidden = false; }, 2500));
  document.querySelectorAll("[data-lang]").forEach(b => b.addEventListener("click", () => {
    lang = b.dataset.lang;
    const url = new URL(location.href);
    if (lang === "en") url.searchParams.set("lang", "en"); else url.searchParams.delete("lang");
    history.replaceState(null, "", url);
    show();
  }));
  window.addEventListener("hashchange", show);
  if (os === "win" && !phone && navigator.userAgentData && navigator.userAgentData.getHighEntropyValues) {
    navigator.userAgentData.getHighEntropyValues(["architecture"]).then(v => { if (v.architecture === "arm") { arm = true; show(); } }).catch(() => {});
  }

  // On a phone: the same address, with the subscription after "#", sent to oneself.
  async function copy(button) {
    try { await navigator.clipboard.writeText(location.href); } catch {
      const area = document.createElement("textarea");
      area.value = location.href;
      document.body.appendChild(area);
      area.select();
      try { document.execCommand("copy"); } catch { /* nothing more to try */ }
      area.remove();
    }
    const word = button.querySelector("[data-t]");
    word.textContent = T().copied;
    setTimeout(() => { word.textContent = T()[word.dataset.t]; }, 2400);
  }
  $("copy").addEventListener("click", () => copy($("copy")));
  $("send").addEventListener("click", async () => {
    if (!navigator.share) return copy($("send"));
    try { await navigator.share({ title: document.title, url: location.href }); } catch (e) { if (!e || e.name !== "AbortError") await copy($("send")); }
  });

  // «Пожаловаться»: the hub counts it for its moderators; nothing about the person is sent, the subscription included.
  const report = $("report");
  $("report-open").addEventListener("click", () => {
    report.hidden = !report.hidden;
    if (!report.hidden) $("report-text").focus();
  });
  report.addEventListener("submit", async e => {
    e.preventDefault();
    const send = $("report-send");
    send.disabled = true;
    $("report-state").textContent = "";
    try {
      const res = await fetch("/api/complaints", {
        method: "POST", headers: { "content-type": "application/json", "x-hub": "1" }, credentials: "omit",
        body: JSON.stringify({ partner: data.id, text: $("report-text").value.slice(0, 1000) }),
      });
      if (!res.ok) throw new Error(String(res.status));
      $("report-state").textContent = T().reportDone;
      $("report-text").value = "";
    } catch {
      $("report-state").textContent = T().reportFail;
      send.disabled = false;
    }
  });
  show();
})();
