// Tekton interface prototype: the screens, the words and how touch is read.
// Address a screen directly for review:  index.html?screen=loading&t=0.6&still=1
//   screen = launch | loading | figure | indoors | outdoors | settings | touch
//   t (loading 0..1), still=1 (freeze time), leaf=1, say=baker|first|hearth, attend=1, zoom=0.7,
//   size=0..3, letters=plain, ground=firm, motion=gentle, hand=left, ring=hidden, notes=0, fail=1, from=loading
(function () {
  'use strict';
  const H = window.Hand, { rng, noise, fbm, lerp, clamp, smooth, pen, wash, blobPts, tracePts, ring } = H;
  const Q = new URLSearchParams(location.search);
  const $ = (id) => document.getElementById(id);
  const stage = $('stage'), sceneCv = $('scene'), marksCv = $('marks'), page = $('page'), sayEl = $('say'), leaf = $('leaf'), ringBtn = $('ringbtn'), proto = $('proto');
  const sc = sceneCv.getContext('2d'), mk = marksCv.getContext('2d');
  const STILL = Q.get('still') === '1';
  const reduceMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  // ---------- what the player has set
  const SET_DEFAULT = { size: 1, letters: 'old', ground: 'light', motion: reduceMotion ? 'gentle' : 'full', steady: 'as it is', hand: 'right', ring: 'shown', tick: 'soft', sound: 'quiet', nights: 'dark as they are' };
  let set = Object.assign({}, SET_DEFAULT), look = Object.assign({}, window.Figures.DEFAULT);
  try { Object.assign(set, JSON.parse(localStorage.getItem('tekton-ui-set') || '{}')); Object.assign(look, JSON.parse(localStorage.getItem('tekton-ui-look') || '{}')); } catch (e) { /* private mode */ }
  for (const k of Object.keys(set)) if (Q.has(k)) set[k] = k === 'size' ? +Q.get(k) : Q.get(k);
  for (const k of Object.keys(look)) if (Q.has(k)) look[k] = +Q.get(k);
  const save = () => { try { localStorage.setItem('tekton-ui-set', JSON.stringify(set)); localStorage.setItem('tekton-ui-look', JSON.stringify(look)); } catch (e) { /* */ } };
  const gentle = () => set.motion === 'gentle';
  function applySet() {
    const c = document.body.classList;
    document.documentElement.style.setProperty('--k', [0.88, 1, 1.2, 1.42][set.size]);
    c.toggle('plain', set.letters === 'plain'); c.toggle('old', set.letters !== 'plain');
    c.toggle('gentle', gentle()); c.toggle('left', set.hand === 'left'); c.toggle('noring', set.ring === 'hidden');
  }

  // ---------- the stage: a phone, upright unless asked otherwise
  let W = 393, Ht = 852, dpr = Math.min(3, window.devicePixelRatio || 1);
  function resize() {
    const vw = window.innerWidth, vh = window.innerHeight, small = vw <= 940 && vh <= 940;
    if (small) { W = vw; Ht = vh; } else if (Q.get('land') === '1') { W = 852; Ht = 393; } else { W = 393; Ht = 852; }
    stage.style.width = W + 'px'; stage.style.height = Ht + 'px';
    stage.style.left = Math.round((vw - W) / 2) + 'px'; stage.style.top = Math.round((vh - Ht) / 2) + 'px';
    for (const c of [sceneCv, marksCv]) { c.width = Math.round(W * dpr); c.height = Math.round(Ht * dpr); }
    document.body.classList.toggle('landscape', W > Ht);
    cache = {};
    if (cur) go(cur, curOpts, true);
  }
  let cache = {};
  const once = (key, make) => cache[key] || (cache[key] = make());

  // ---------- small things drawn by hand for the written pages
  function svgUrl(svg) { return 'url("data:image/svg+xml;utf8,' + encodeURIComponent(svg) + '")'; }
  // the stroke under what you chose: a nib pulled once, never the same twice
  function underline(seed, color) {
    const s = H.hash(seed) % 997, up = [], dn = [];
    for (let i = 0; i <= 20; i++) {
      const t = i / 20, x = 1 + t * 98, mid = 5 + (fbm(t * 2.1 + s, 3, s, 2) - 0.5) * 3.4 + t * (noise(s, 1, 2) - 0.5) * 2;
      const wd = (0.5 + 1.3 * fbm(t * 3 + s, 9, s + 4, 2)) * Math.min(1, t * 9 + 0.25, (1 - t) * 5 + 0.1);
      up.push(x.toFixed(1) + ' ' + (mid - wd).toFixed(2)); dn.unshift(x.toFixed(1) + ' ' + (mid + wd).toFixed(2));
    }
    return svgUrl('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 10" preserveAspectRatio="none"><path d="M' + up.join(' L') + ' L' + dn.join(' L') + 'Z" fill="' + color + '"/></svg>');
  }
  // a dab of pigment tried on the margin; ringed by hand when chosen
  function dab(c, seed, on) {
    const col = 'rgb(' + c.join(',') + ')', p = (r, sd, rough) => { const b = blobPts(22, 22, r, sd, rough, 18); let d = 'M' + ((b[17][0] + b[0][0]) / 2).toFixed(1) + ' ' + ((b[17][1] + b[0][1]) / 2).toFixed(1); for (let i = 0; i < 18; i++) { const a = b[i], n = b[(i + 1) % 18]; d += ' Q' + a[0].toFixed(1) + ' ' + a[1].toFixed(1) + ' ' + ((a[0] + n[0]) / 2).toFixed(1) + ' ' + ((a[1] + n[1]) / 2).toFixed(1); } return d + 'Z'; };
    let svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 44 44"><path d="' + p(12.5, seed, 0.3) + '" fill="' + col + '" opacity="0.7"/><path d="' + p(10.5, seed + 'b', 0.36) + '" fill="' + col + '" opacity="0.75"/><path d="' + p(12.9, seed, 0.3) + '" fill="none" stroke="rgb(' + c.map(v => v * 0.62 | 0).join(',') + ')" stroke-width="0.7" opacity="0.5"/>';
    if (on) {
      const s = H.hash(seed) % 599; let d = '';
      for (let i = 0; i <= 30; i++) { const t = i / 30, a = -2 + t * 6.7, rr = 18 * (1 + (fbm(t * 2 + s, 2, s, 2) - 0.5) * 0.16 + t * 0.05); d += (i ? ' L' : 'M') + (22 + Math.cos(a) * rr).toFixed(1) + ' ' + (22 + Math.sin(a) * rr * 0.94).toFixed(1); }
      svg += '<path d="' + d + '" fill="none" stroke="#7c3016" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/>';
    }
    return svgUrl(svg + '</svg>');
  }
  function el(tag, cls, html) { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e; }
  function act(text, fn, second) { const b = el('button', 'act' + (second ? ' second' : ''), text); if (!second) b.style.backgroundImage = underline(text, getComputedStyle(document.documentElement).getPropertyValue(document.body.classList.contains('night') ? '--mist' : '--rust').trim()); b.addEventListener('click', fn); return b; }
  // a row of words to choose between; the chosen one is inked and underlined
  function choice(label, values, get, put, labels) {
    const row = el('div', 'row'); row.setAttribute('role', 'radiogroup'); row.setAttribute('aria-label', label);
    if (label) row.appendChild(el('span', 'what', label));
    values.forEach((v, i) => {
      const b = el('button', 'opt', labels ? labels[i] : v); b.setAttribute('role', 'radio');
      const paint = () => { const on = get() === v; b.classList.toggle('on', on); b.setAttribute('aria-checked', on); b.style.backgroundImage = on ? underline(label + v, '#7c3016') : 'none'; };
      b.addEventListener('click', () => { put(v); row.querySelectorAll('.opt').forEach(o => o.paint()); });
      b.paint = paint; paint(); row.appendChild(b);
    });
    return row;
  }
  function dabs(label, list, get, put) {
    const row = el('div', 'row dabs'); row.setAttribute('role', 'radiogroup'); row.setAttribute('aria-label', label);
    if (label === 'Skin') row.appendChild(el('span', 'what', label));
    list.forEach((it, i) => {
      const b = el('button', 'dab'); b.setAttribute('role', 'radio'); b.setAttribute('aria-label', label + (it[0] ? ': ' + it[0] : ' ' + (i + 1) + ' of ' + list.length));
      const paint = () => { b.style.backgroundImage = dab(it[1], label + i, get() === i); b.setAttribute('aria-checked', get() === i); };
      b.addEventListener('click', () => { put(i); row.querySelectorAll('.dab').forEach(o => o.paint()); });
      b.paint = paint; paint(); row.appendChild(b);
    });
    return row;
  }

  // ---------- words said over the world
  let sayText = '', sayUntil = 0, sayShade = 0;
  function say(html, seconds) {
    if (!html) { sayEl.classList.remove('on'); sayUntil = 0; return; }
    if (html === sayText && sayEl.classList.contains('on')) return;
    sayText = html; sayEl.innerHTML = html; sayEl.classList.add('on');
    sayUntil = STILL ? 0 : performance.now() + (seconds || 9) * 1000;
  }
  function drawSayShade(now, dt) {
    const on = sayEl.classList.contains('on');
    if (sayUntil && now > sayUntil) say('');
    sayShade = STILL || gentle() ? (on ? 1 : 0) : clamp(sayShade + (on ? dt : -dt) / 1.2, 0, 1);
    if (sayShade <= 0.01 || !sayText) return;
    const r = sayEl.getBoundingClientRect(), s = stage.getBoundingClientRect();
    // the shade follows the words themselves, not their box: measure the ink
    const rg = document.createRange(); rg.selectNodeContents(sayEl); const rr = rg.getBoundingClientRect();
    const cx = (rr.left + rr.right) / 2 - s.left, cy = (r.top + r.bottom) / 2 - s.top;
    // the sheet is cut generously so the shade thins to nothing well inside it: no edge is ever seen
    const bw = rr.width * 1.7 + 120, bh = r.height * 2.1 + 150, firm = set.ground === 'firm';
    const sp = soft('shade' + sayText.length + firm + Math.round(bw) + 'x' + Math.round(bh), bw, bh, 8, (x, w2, h2) => {
      const rx = w2 * 0.33, ry = h2 * 0.3;
      wash(x, w2 / 2, h2 / 2, rx, '#0b0a09', 'shade' + sayText.length, { alpha: firm ? 0.42 : 0.2, sy: ry / rx, rough: 0.2, layers: 3 });
      wash(x, w2 / 2, h2 / 2, rx * 0.74, '#0b0a09', 'shade2' + sayText.length, { alpha: firm ? 0.3 : 0.1, sy: ry / rx, rough: 0.26, layers: 2 });
    });
    mk.save(); mk.globalAlpha = sayShade; mk.imageSmoothingQuality = 'high'; mk.drawImage(sp, cx - bw / 2, cy - bh / 2, bw, bh); mk.restore();
  }

  // something soft, painted small once and kept: drawn up large it has the edges a blur would give
  function soft(key, w, h, q, paint) {
    return once('soft:' + key, () => { const c = el('canvas'); c.width = Math.ceil(w / q); c.height = Math.ceil(h / q); const x = c.getContext('2d'); x.scale(1 / q, 1 / q); paint(x, w, h); return c; });
  }

  // ---------- the ring
  let ringFade = 1;
  function drawRing(alpha) {
    if (set.ring === 'hidden' || alpha <= 0.01) return;
    const x = set.hand === 'left' ? 38 : W - 38, y = Ht - 50;
    ring(mk, x + 0.8, y + 1, 12, { color: '#0c0a08', w: 3.4, alpha: 0.4 * alpha, seed: 'the-ring' });
    ring(mk, x, y, 12, { color: '#f1ead8', w: 1.7, alpha: 0.86 * alpha, seed: 'the-ring' });
  }

  // ---------- the leaf
  let leafOpen = false, mind = [];
  function openLeaf() {
    leafOpen = true; leaf.hidden = false; leaf.innerHTML = '';
    const cv = el('canvas'); leaf.appendChild(cv);
    const m = el('div', 'mind');
    (mind.length ? mind : ['Nothing presses. The morning is your own.']).forEach(t => m.appendChild(el('p', '', t)));
    leaf.appendChild(m);
    const ways = el('div', 'ways');
    ways.appendChild(act('The chart', () => { closeLeaf(); say('From here the ground falls away to the island and the chart. <i>That passage is being built apart from this prototype.</i>', 8); }));
    ways.appendChild(el('p', 'hint', 'or draw two fingers together, and keep going'));
    ways.appendChild(act('Who you are', () => { closeLeaf(); go('figure', { from: cur }); }));
    ways.appendChild(act('How to touch the world', () => { closeLeaf(); go('touch', { from: cur }); }));
    ways.appendChild(act('Settings', () => { closeLeaf(); go('settings', { from: cur }); }));
    leaf.appendChild(ways);
    // the sheet itself: vellum with a torn upper edge, made to the size the words need
    const r = leaf.getBoundingClientRect(), lw = r.width, lh = r.height;
    cv.width = Math.round(lw * dpr); cv.height = Math.round(lh * dpr);
    const c = cv.getContext('2d'); c.scale(dpr, dpr);
    const side = W > Ht, edge = [];
    if (!side) { for (let x = -4; x <= lw + 4; x += 5) edge.push([x, 20 + (fbm(x / 70, 3, 5, 4) - 0.5) * 22 + (noise(x / 4, 1, 9) - 0.5) * 2.4]); edge.push([lw + 4, lh + 4], [-4, lh + 4]); }
    else if (set.hand === 'left') { for (let y = -4; y <= lh + 4; y += 5) edge.push([lw - 20 + (fbm(y / 70, 3, 5, 4) - 0.5) * 22 + (noise(y / 4, 1, 9) - 0.5) * 2.4, y]); edge.push([-4, lh + 4], [-4, -4]); }
    else { for (let y = -4; y <= lh + 4; y += 5) edge.push([20 + (fbm(y / 70, 3, 5, 4) - 0.5) * 22 + (noise(y / 4, 1, 9) - 0.5) * 2.4, y]); edge.push([lw + 4, lh + 4], [lw + 4, -4]); }
    c.save(); c.shadowColor = 'rgba(0,0,0,0.5)'; c.shadowBlur = 26; c.shadowOffsetY = -2;
    c.beginPath(); edge.forEach((p, i) => i ? c.lineTo(p[0], p[1]) : c.moveTo(p[0], p[1])); c.closePath(); c.fillStyle = '#e7ddc4'; c.fill(); c.restore();
    c.save(); c.beginPath(); edge.forEach((p, i) => i ? c.lineTo(p[0], p[1]) : c.moveTo(p[0], p[1])); c.closePath(); c.clip();
    c.drawImage(once('paper-leaf' + lw + 'x' + lh, () => H.paper(lw, lh, 1, 'leaf')), 0, 0, lw, lh);
    c.restore();
    // the torn edge shows the skin's pale inside
    c.globalAlpha = 0.5; c.strokeStyle = '#f6f0e0'; c.lineWidth = 1.6; c.beginPath(); edge.slice(0, -2).forEach((p, i) => i ? c.lineTo(p[0], p[1]) : c.moveTo(p[0], p[1])); c.stroke();
  }
  function closeLeaf() { leafOpen = false; leaf.hidden = true; }
  ringBtn.addEventListener('click', (e) => { e.stopPropagation(); leafOpen ? closeLeaf() : openLeaf(); });

  // ---------- screens
  let cur = null, curOpts = {}, T0 = performance.now();
  const screens = {};
  function note(t) { proto.textContent = Q.get('notes') === '0' ? '' : t; }
  function go(name, opts, same) {
    if (cur && screens[cur].leave && !same) screens[cur].leave();
    cur = name; curOpts = opts || {};
    closeLeaf(); if (!same) say('');
    page.hidden = true; page.innerHTML = ''; page.scrollTop = 0;
    document.body.className = '';
    applySet();
    document.body.classList.add(name); document.body.classList.toggle('landscape', W > Ht);
    T0 = performance.now();
    screens[name].enter(curOpts);
  }
  const paperFull = () => once('paper', () => H.paper(W, Ht, dpr, 'page'));

  // ===== first launch: night over the sea, and one honest question
  function buildNight() {
    const c = el('canvas'); c.width = Math.round(W * dpr); c.height = Math.round(Ht * dpr);
    const x = c.getContext('2d'); x.scale(dpr, dpr);
    const hz = Ht * (W > Ht ? 0.5 : 0.36);
    let g = x.createLinearGradient(0, 0, 0, hz);
    g.addColorStop(0, '#0c1216'); g.addColorStop(0.6, '#26333a'); g.addColorStop(1, '#55646a');
    x.fillStyle = g; x.fillRect(0, 0, W, hz);
    g = x.createRadialGradient(W * 0.84, hz, 0, W * 0.84, hz, W * 0.9);   // where the day will come from
    g.addColorStop(0, 'rgba(160,138,112,0.5)'); g.addColorStop(1, 'rgba(160,138,112,0)');
    x.fillStyle = g; x.fillRect(0, 0, W, hz);
    // the island far off: a worn cone with a broken lip, its foot lost in the mist
    const ix = W * (W > Ht ? 0.3 : 0.4), iw = Math.min(W * 0.62, 300);
    x.save(); x.filter = 'blur(1.2px)'; x.fillStyle = '#27333a';
    x.beginPath(); x.moveTo(ix - iw * 0.9, hz + 2);
    for (let i = 0; i <= 80; i++) {
      const t = i / 80, u = (t - 0.5) * 2;
      let y = Math.exp(-Math.pow((u + 0.05) / 0.34, 2)) * 64 + Math.exp(-Math.pow((u - 0.55) / 0.2, 2)) * 17 + Math.exp(-Math.pow((u + 0.62) / 0.16, 2)) * 11;
      y -= Math.exp(-Math.pow((u + 0.03) / 0.07, 2)) * 13;     // the caldera
      y += (fbm(t * 9, 2, 3, 3) - 0.5) * 6;
      x.lineTo(ix + u * iw * 0.9, hz - Math.max(0, y) * (iw / 300));
    }
    x.lineTo(ix + iw * 0.9, hz + 2); x.closePath(); x.fill(); x.restore();
    for (const [sx, sh2] of [[ix + iw * 1.02, 10], [ix + iw * 1.1, 6], [ix - iw * 1.0, 7]]) { x.fillStyle = '#2b373d'; tracePts(x, blobPts(sx, hz - sh2 * 0.4, sh2, 'nstack' + sx, 0.3, 10).map(p => [sx + (p[0] - sx) * 0.5, p[1]]), true); x.fill(); }
    // the sea
    g = x.createLinearGradient(0, hz, 0, Ht);
    g.addColorStop(0, '#3d4b51'); g.addColorStop(0.16, '#222d32'); g.addColorStop(0.6, '#10161a'); g.addColorStop(1, '#090c0e');
    x.fillStyle = g; x.fillRect(0, hz, W, Ht - hz);
    const r = rng('night-sea');
    for (let i = 0; i < 150; i++) { const t = r() * r(), y = hz + 3 + t * (Ht - hz) * 0.75, xx = r() * W, l = 10 + r() * 50 * (0.3 + t * 2); if (fbm(xx / 120, y / 30, 5, 3) < 0.48) continue; pen(x, [[xx, y], [xx + l * 0.5, y + (r() - 0.5) * 1.5], [xx + l, y]], { w: 0.5 + t * 1.6, color: '#8c9a9c', alpha: 0.22 * (1 - t * 0.7), seed: 'sw' + i, wobble: 0.3, taper: 0.4 }); }
    // mist on the water, hiding the island's foot
    const q = 4, mw = Math.ceil(W / q), mh = Math.ceil(Ht / q), m = el('canvas'); m.width = mw; m.height = mh;
    const mx = m.getContext('2d'), im = mx.createImageData(mw, mh), d = im.data;
    for (let j = 0; j < mh; j++) for (let i = 0; i < mw; i++) {
      const X = i * q, Y = j * q, band = Math.exp(-Math.pow((Y - hz - 6) / (Ht * 0.05), 2)) + 0.5 * Math.exp(-Math.pow((Y - hz - Ht * 0.14) / (Ht * 0.09), 2));
      const v = fbm(X / 130, Y / 34, 61, 5), a = smooth(0.3, 0.72, v) * band * 0.75, o = (j * mw + i) * 4;
      d[o] = 132; d[o + 1] = 146; d[o + 2] = 150; d[o + 3] = a * 255;
    }
    mx.putImageData(im, 0, 0); x.imageSmoothingQuality = 'high'; x.drawImage(m, 0, 0, W, Ht);
    // one hearth alight, low on the shore: small, steady, and it does not twinkle
    g = x.createRadialGradient(ix + iw * 0.31, hz - 3, 0, ix + iw * 0.31, hz - 3, 16);
    g.addColorStop(0, 'rgba(240,168,90,0.55)'); g.addColorStop(0.2, 'rgba(230,140,70,0.16)'); g.addColorStop(1, 'rgba(230,140,70,0)');
    x.fillStyle = g; x.fillRect(ix + iw * 0.31 - 18, hz - 21, 36, 36);
    x.fillStyle = '#f6c890'; x.beginPath(); x.arc(ix + iw * 0.31, hz - 3, 0.9, 0, 7); x.fill();
    // the lower sea darkens for the words
    g = x.createLinearGradient(0, Ht * 0.45, 0, Ht); g.addColorStop(0, 'rgba(6,8,9,0)'); g.addColorStop(1, 'rgba(6,8,9,0.55)');
    x.fillStyle = g; x.fillRect(0, Ht * 0.45, W, Ht * 0.55);
    return c;
  }
  screens.launch = {
    enter(o) {
      document.body.classList.add('night', 'onpage'); page.hidden = false;
      page.appendChild(el('h1', '', 'Tekton'));
      page.appendChild(el('p', 'lead', 'Under this mist there is an island with the shape of the streets you know.'));
      const p = el('p', '', 'To raise it, the game must learn where you are standing, once. It fetches the map of that neighbourhood and the lie of its ground, and builds the island here, on this phone. That takes a few minutes, and it is done only once.'); p.style.marginTop = '1em'; page.appendChild(p);
      page.appendChild(el('p', 'note', 'The map service learns roughly which neighbourhood was asked for, to within a mile or so. Nothing nearer than that leaves this phone.'));
      const a = act('Begin from where I stand', () => go('loading', {})); a.style.marginTop = '1.1em'; page.appendChild(a);
      const else1 = el('p', 'note', 'Another place is given as two numbers, north and east, as on a chart. The game asks no service to find an address for you. <i>(The two fields are not built in this prototype.)</i>'); else1.hidden = !o.other;
      page.appendChild(act('Begin from another place', () => { else1.hidden = !else1.hidden; }, true));
      page.appendChild(else1);
      note('PROTOTYPE · first launch · the night sea is painted here, in the browser');
    },
    frame() { sc.setTransform(1, 0, 0, 1, 0, 0); sc.drawImage(once('night', buildNight), 0, 0); }
  };

  // ===== loading: the island drawn in ink as it is made
  let loadT = Q.has('t') ? +Q.get('t') : 0, loadRun = false, island = null, logEl = null, footEl = null, headEl = null;
  const LOAD_SECONDS = 48;   // acted. The real build takes minutes and reports its own progress.
  function loadLines(t) {
    const D = window.OLD_TOWN, n = { streets: D.s.length, soundings: 101 * 101, roofs: D.b.length, trees: D.t.length }, S = window.Island.STAGES, f = (i) => clamp((t - S[i].from) / (S[i].to - S[i].from), 0, 1), num = (v) => Math.round(v).toLocaleString('en-GB');
    const lines = [];
    const put = (i, doing, done) => { if (t >= S[i].to) lines.push([done, false]); else if (t >= S[i].from) lines.push([doing, true]); };
    put(0, 'The streets you know: ' + num(f(0) * n.streets) + ' of ' + num(n.streets) + ' lanes and tracks', 'The streets you know: ' + num(n.streets) + ' lanes and tracks');
    put(1, 'The lie of the ground: ' + num(f(1) * n.soundings) + ' of ' + num(n.soundings) + ' soundings', 'The lie of the ground, from ' + num(n.soundings) + ' soundings');
    put(2, 'A shore, where the map gives out', 'A shore, where the map gives out');
    put(3, 'Roofs, each on its own footprint: ' + num(f(3) * n.roofs) + ' of ' + num(n.roofs), 'Roofs, each on its own footprint: ' + num(n.roofs));
    put(4, 'Trees, walls and plots: ' + num(f(4) * n.trees) + ' of ' + num(n.trees) + ' trees', 'Trees, walls and plots');
    put(5, 'The sea, and the mist over it', 'The sea, and the mist over it');
    put(6, 'Your hearth', 'Your hearth is lit');
    return lines;
  }
  function drawingBox() { const d = $('drawing').getBoundingClientRect(), s = stage.getBoundingClientRect(); return { x: d.left - s.left - 14, y: d.top - s.top, w: d.width + 28, h: d.height }; }
  screens.loading = {
    enter(o) {
      document.body.classList.add('onpage'); page.hidden = false;
      const side = W > Ht ? el('div', 'side') : page;
      headEl = el('h1', '', 'The island is being made');
      const drawing = el('div'); drawing.id = 'drawing';
      logEl = el('div'); logEl.id = 'log'; logEl.setAttribute('aria-live', 'polite');
      footEl = el('div', 'foot');
      if (W > Ht) { page.appendChild(drawing); side.appendChild(headEl); side.appendChild(logEl); side.appendChild(footEl); page.appendChild(side); }
      else { page.appendChild(headEl); page.appendChild(drawing); page.appendChild(logEl); page.appendChild(footEl); }
      this.fail = Q.get('fail') === '1' || o.fail;
      this.box = drawingBox();
      island = once('island', () => window.Island.build(this.box, dpr, window.Outdoors.HOME));
      this.mask = once('island-mask', () => {      // the drawing has no frame: it thins away at its edges
        const b = this.box, c = el('canvas'); c.width = Math.round(W * dpr); c.height = Math.round(Ht * dpr);
        const x = c.getContext('2d'); x.scale(dpr, dpr); x.filter = 'blur(13px)';
        wash(x, b.x + b.w / 2, b.y + b.h / 2, b.w * 0.5, '#000', 'mask', { alpha: 1, sy: b.h / b.w * 0.97, rough: 0.06, layers: 1 });
        return c;
      });
      this.tmp = once('island-tmp', () => { const c = el('canvas'); c.width = Math.round(W * dpr); c.height = Math.round(Ht * dpr); return c; });
      this.lastLog = ''; this.shown = -1;
      loadRun = !STILL && !this.fail && loadT < 1;
      note('PROTOTYPE · the streets and counts are the Old Town sample · the clock is acted (' + LOAD_SECONDS + ' s here, minutes on a phone)');
    },
    frame(now, dt) {
      if (loadRun) loadT = Math.min(1, loadT + dt / LOAD_SECONDS);
      const t = this.fail ? Math.min(loadT || 0.31, 0.31) : loadT;
      // gentle motion: the drawing is shown stage by stage, without the pen moving
      const shownT = gentle() ? (island.STAGES.filter(s => s.to <= t).pop() || { to: 0 }).to : t;
      island.drawUpTo(shownT);
      sc.setTransform(1, 0, 0, 1, 0, 0); sc.drawImage(paperFull(), 0, 0);
      const tx = this.tmp.getContext('2d');
      tx.setTransform(1, 0, 0, 1, 0, 0); tx.globalCompositeOperation = 'source-over'; tx.clearRect(0, 0, this.tmp.width, this.tmp.height);
      tx.fillStyle = '#fff'; tx.fillRect(0, 0, this.tmp.width, this.tmp.height);
      tx.setTransform(dpr, 0, 0, dpr, 0, 0);
      island.show(tx, gentle() ? (shownT >= 0.37 ? 1 : 0) : shownT);
      tx.setTransform(1, 0, 0, 1, 0, 0); tx.globalCompositeOperation = 'destination-in'; tx.drawImage(this.mask, 0, 0);
      sc.globalCompositeOperation = 'multiply'; sc.drawImage(this.tmp, 0, 0); sc.globalCompositeOperation = 'source-over';
      // the written account under the drawing
      const lines = loadLines(t), key = lines.map(l => l[0]).join('|') + this.fail;
      if (key !== this.lastLog) {
        this.lastLog = key;
        logEl.innerHTML = '';
        lines.forEach(l => logEl.appendChild(el('p', l[1] && !this.fail ? 'now' : '', l[0])));
      }
      const state = this.fail ? 'fail' : t >= 1 ? 'done' : Math.ceil((1 - t) * 4);
      if (state !== this.shown) {
        this.shown = state; footEl.innerHTML = '';
        if (state === 'fail') {
          headEl.textContent = 'The island is half made';
          footEl.appendChild(el('p', '', 'The map could not be fetched: there is no way through to the network just now. Nothing is lost. What is drawn is kept, and the work goes on from here.'));
          footEl.appendChild(act('Try again', () => { this.fail = false; loadRun = true; headEl.textContent = 'The island is being made'; }));
        } else if (state === 'done') {
          headEl.textContent = 'The island is made';
          footEl.appendChild(act('Wake at your own hearth', () => go('indoors', { first: true })));
        } else {
          const mins = ['', 'Less than a minute more', 'About two minutes more', 'About three minutes more', 'About four minutes more'][state];
          footEl.appendChild(el('p', 'note', mins + ', going by the work so far. It is made once, and kept.'));
          footEl.appendChild(act('Meanwhile, say who you are', () => go('figure', { from: 'loading' })));
        }
        footEl.appendChild(el('p', 'credit', 'Streets and footprints © OpenStreetMap contributors'));
      }
    }
  };

  // ===== choosing your figure
  screens.figure = {
    enter(o) {
      document.body.classList.add('onpage'); page.hidden = false;
      this.from = o.from || Q.get('from') || 'indoors';
      page.appendChild(el('h1', '', 'Who walks out of this door?'));
      const st = el('div'); st.id = 'study';
      st.appendChild(Object.assign(el('span', '', 'A placeholder drawing. The true figure will be as real as the houses.'), { style: 'left:0;bottom:6px;width:112px' }));
      st.appendChild(Object.assign(el('span', '', 'as you are seen out of doors (placeholder)'), { style: 'right:0;bottom:6px;width:118px;text-align:right' }));
      page.appendChild(st);
      const C = window.Figures.CHOICES, redraw = () => { this.dirty = true; save(); };
      page.appendChild(choice('', [0, 1], () => look.who, v => { look.who = v; redraw(); }, C.who));
      page.appendChild(choice('Hair', [0, 1, 2, 3], () => look.hair, v => { look.hair = v; redraw(); }, C.hair));
      page.appendChild(dabs('Hair colour', C.hairC, () => look.hairC, v => { look.hairC = v; redraw(); }));
      page.appendChild(choice('Clothes', [0, 1, 2, 3], () => look.clothes, v => { look.clothes = v; redraw(); }, C.clothes));
      page.appendChild(dabs('Dye', C.clothC, () => look.clothC, v => { look.clothC = v; redraw(); }));
      const sk = dabs('Skin', C.skinC, () => look.skinC, v => { look.skinC = v; redraw(); }); page.appendChild(sk);
      const foot = el('div', 'foot');
      foot.appendChild(el('p', 'note', 'Change this whenever you like, at the chest by your door.'));
      foot.appendChild(act('This is me', () => go(this.from === 'loading' ? 'loading' : this.from, {})));
      page.appendChild(foot);
      if (this.from === 'loading') { this.prog = el('button', 'progress act second', ''); this.prog.addEventListener('click', () => go('loading', {})); page.appendChild(this.prog); } else this.prog = null;
      this.dirty = true; this.pic = el('canvas'); this.pic.width = sceneCv.width; this.pic.height = sceneCv.height;
      page.addEventListener('scroll', () => { this.dirty = true; });
      note('PROTOTYPE · figures are placeholder drawings made in the browser');
    },
    frame(now, dt) {
      if (this.prog) {
        if (loadRun) loadT = Math.min(1, loadT + dt / LOAD_SECONDS);
        const l = loadLines(loadT).pop(); const txt = loadT >= 1 ? 'The island is made. Go and see' : 'The island: ' + (l ? l[0].charAt(0).toLowerCase() + l[0].slice(1) : 'begun');
        if (txt !== this.prog.textContent) this.prog.textContent = txt;
      }
      if (!this.dirty) return; this.dirty = false;
      sc.setTransform(1, 0, 0, 1, 0, 0); sc.drawImage(paperFull(), 0, 0);
      const st = $('study').getBoundingClientRect(), s = stage.getBoundingClientRect();
      const x0 = st.left - s.left, y0 = st.top - s.top, T = st.height * 0.8;
      sc.setTransform(dpr, 0, 0, dpr, 0, 0);
      window.Figures.study(sc, x0 + st.width * 0.47, y0 + st.height - 22, T, look);
      // from above, on a scrap of ground, as the game shows you out of doors
      const gx = x0 + st.width - 50, gy = y0 + st.height * 0.56;
      wash(sc, gx, gy + 6, 46, '#6f7350', 'patch', { alpha: 0.3, sy: 0.6, rough: 0.35 });
      wash(sc, gx + 6, gy + 10, 30, '#7c6a52', 'patch2', { alpha: 0.3, sy: 0.5, rough: 0.4 });
      window.Outdoors.walker(sc, gx, gy + 14, 44, window.Figures.resolve(look), 0.9, -Math.PI / 2, false);
    }
  };

  // ===== indoors: through your own eyes
  let room = null, banked = 0;
  screens.indoors = {
    enter(o) {
      room = once('room', () => window.Indoors.build(W, Ht, dpr));
      this.pan = clamp(W > Ht ? (room.hearth[0] + room.door[0]) / 2 - W / 2 : room.hearth[0] - W * 0.2 + 26, 0, room.PW - W);
      this.attend = Q.get('attend') === '1' ? { x: room.hearth[0] - this.pan, y: room.hearth[1] - 20, t: 4, thing: 'hearth' } : null;
      if (Q.has('banked')) banked = +Q.get('banked');
      const s = Q.get('say');
      if (s === 'hearth') say('Ash drawn over the coals, slowly. <i>Too close, and it is cold stone by morning.</i>');
      else if (o.first || s === 'first') say('Your own hearth. <i>Slide a finger to look about you.</i>', 10);
      if (Q.get('leaf') === '1') { mind = ['The baker is short of dry kindling.', 'Your hearth was banked last night. See whether it lived.']; openLeaf(); }
      note('PROTOTYPE · indoors, first person · placeholder room painted in the browser');
    },
    frame(now, dt, time) {
      sc.setTransform(1, 0, 0, 1, 0, 0);
      sc.drawImage(room.canvas, Math.round(this.pan * dpr), 0, W * dpr, Ht * dpr, 0, 0, W * dpr, Ht * dpr);
      sc.setTransform(dpr, 0, 0, dpr, -this.pan * dpr, 0);
      if (this.attend && this.attend.thing === 'hearth' && !STILL) banked = Math.min(1, banked + dt / 14);
      window.Indoors.fire(sc, room, gentle() ? 3 : time, banked);
      drawAttend(this.attend, dt, 'warm');
      drawRing(leafOpen ? 0 : 0.8);
    },
    tap(x, y) {
      const px = x + this.pan;
      if (Math.abs(px - room.door[0]) < room.door[2] * 0.9 && Math.abs(y - room.door[1]) < room.door[3] * 0.6) return go('outdoors', { fromDoor: true });
      if (Math.hypot(px - room.chest[0], y - room.chest[1]) < 60) return go('figure', { from: 'indoors' });
    },
    drag(dx) { this.pan = clamp(this.pan - dx, 0, room.PW - W); },
    hold(x, y) {
      const px = x + this.pan, near = Math.hypot(px - room.hearth[0], y - room.hearth[1]) < 120;
      this.attend = { x, y, t: 0, thing: near ? 'hearth' : 'place' };
    },
    held(t) { if (this.attend && this.attend.thing === 'hearth' && t > 3.5) say('Ash drawn over the coals, slowly. <i>Too close, and it is cold stone by morning.</i>', 7); },
    release() { this.attend = null; }
  };

  // ===== outdoors: from above, your own figure walking, and nothing else on the screen
  let world = null;
  const VIEW = 24;       // points per metre at rest: about 16 m of lane across an upright phone
  const me = { x: 0, y: 0, tx: 0, ty: 0, heading: -Math.PI / 2, phase: 0, moving: false, enter: null };
  function inside(pts, x, y) { let c = false; for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) { const a = pts[i], b = pts[j]; if ((a[1] > y) !== (b[1] > y) && x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) + a[0]) c = !c; } return c; }
  const houseAt = (x, y) => world.houses.find(h => inside(h.pts, x, y));
  screens.outdoors = {
    enter(o) {
      world = once('world', () => window.Outdoors.build(VIEW * dpr));
      const hd = world.homeHouse.door || world.home;
      if (o.fromDoor || !this.placed) { me.x = hd[0]; me.y = hd[1] - 0.6; me.tx = me.x; me.ty = me.y; this.placed = true; }
      this.zoom = Q.has('zoom') ? +Q.get('zoom') : 1; this.cam = null; this.attend = null; this.met = false; this.hinted = 0;
      const at = Q.get('at');
      if (at === 'baker' && world.baker) { me.x = world.baker.door[0] - 1.7; me.y = world.baker.door[1] - 1.3; me.heading = 0.6; }
      if (at === 'lane') { const d = world.homeHouse.door || world.home; me.x = d[0] + 3.2; me.y = d[1] - 4.4; me.heading = -0.7; me.phase = 1.1; }
      me.tx = me.x; me.ty = me.y;
      if (Q.get('walk') === '1') { me.moving = true; me.phase = 1.2; }
      const s = Q.get('say');
      if (s === 'baker') { say('The baker’s oven is cold. A sack of kindling leans by the door, dark with last night’s rain.'); mind = ['The baker is short of dry kindling.']; }
      else if (o.fromDoor) { say('<i>Touch where you would go.</i>', 7); this.hinted = 1; }
      if (Q.get('attend') === '1') this.attend = { x: W * 0.55, y: Ht * 0.47, t: 5, thing: 'place' };
      if (Q.get('leaf') === '1') { mind = ['The baker is short of dry kindling.', 'Your hearth was banked last night. See whether it lived.']; openLeaf(); }
      note('PROTOTYPE · outdoors, from above · placeholder painting from the Old Town sample · the figure is a placeholder');
    },
    view() {     // the walker stands a little below the middle, so the thumb covers what is behind them
      const z = this.zoom, v = VIEW * z, fy = W > Ht ? 0.55 : 0.57;
      const halfW = W / v / 2, up = Ht * fy / (v * world.KY), down = Ht * (1 - fy) / (v * world.KY);
      const cx = clamp(me.x, world.CX - world.RX + halfW, world.CX + world.RX - halfW), cy = clamp(me.y, world.CY - world.RY + down + 0.5, world.CY + world.RY - up + 5 / world.KY);
      if (!this.cam || STILL || gentle()) this.cam = [cx, cy]; else { this.cam[0] += (cx - this.cam[0]) * 0.08; this.cam[1] += (cy - this.cam[1]) * 0.08; }
      const p = world.P(this.cam[0], this.cam[1]);       // scene pixels of the point under the walker's place
      return { z, sx: p[0] - W * dpr / 2 / z, sy: p[1] - Ht * fy * dpr / z, sw: W * dpr / z, sh: Ht * dpr / z };
    },
    toWorld(x, y) { const v = this.view(), px = v.sx + x * dpr / v.z, py = v.sy + y * dpr / v.z; return [px / world.S + world.CX - world.RX, world.CY + world.RY - (py - 5 * world.S) / (world.KY * world.S)]; },
    toScreen(wx, wy, wz) { const v = this.view(), p = world.P(wx, wy, wz); return [(p[0] - v.sx) * v.z / dpr, (p[1] - v.sy) * v.z / dpr]; },
    frame(now, dt, time) {
      // walk
      const dx = me.tx - me.x, dy = me.ty - me.y, dist = Math.hypot(dx, dy);
      if (dist > 0.08 && !STILL) {
        const speed = dist > 9 ? 3.4 : 1.5, step = Math.min(dist, speed * dt), nx = me.x + dx / dist * step, ny = me.y + dy / dist * step;
        const hit = houseAt(nx, ny);
        if (hit) { me.tx = me.x; me.ty = me.y; if (me.enter === hit && hit === world.homeHouse) { me.enter = null; return go('indoors', {}); } }
        else { me.x = nx; me.y = ny; me.heading = Math.atan2(dy, dx); me.phase += step * 4.2; me.moving = true; }
      } else if (!STILL) {
        if (me.moving && world.baker && !this.met && Math.hypot(me.x - world.baker.door[0], me.y - world.baker.door[1]) < 3.2) { this.met = true; say('The baker’s oven is cold. A sack of kindling leans by the door, dark with last night’s rain.', 11); mind = ['The baker is short of dry kindling.']; }
        else if (me.moving && this.hinted === 1) { this.hinted = 2; say('<i>Touch a thing and stay with it, and you attend to it.</i>', 8); }
        me.moving = false;
      }
      const v = this.view();
      sc.setTransform(1, 0, 0, 1, 0, 0); sc.fillStyle = '#9aa3a2'; sc.fillRect(0, 0, W * dpr, Ht * dpr);
      sc.imageSmoothingQuality = 'high';
      sc.drawImage(world.canvas, v.sx, v.sy, v.sw, v.sh, 0, 0, W * dpr, Ht * dpr);
      // the walker, hidden by whatever stands between them and us
      const wp = world.P(me.x, me.y), box = Math.round(3.2 * world.S), tmp = once('walker-tmp', () => { const c = el('canvas'); c.width = box; c.height = box; return c; }), tx = tmp.getContext('2d');
      tx.setTransform(1, 0, 0, 1, 0, 0); tx.globalCompositeOperation = 'source-over'; tx.clearRect(0, 0, box, box);
      window.Outdoors.walker(tx, box / 2, box * 0.78, world.S, window.Figures.resolve(look), me.phase, me.heading, !me.moving);
      tx.globalCompositeOperation = 'destination-out'; tx.setTransform(1, 0, 0, 1, -(wp[0] - box / 2), -(wp[1] - box * 0.78));
      for (const h of world.houses) if (h.cy < me.y && Math.abs(h.cx - me.x) < 22 && me.y - h.cy < 26) tx.fill(h.sil);
      sc.drawImage(tmp, (wp[0] - box / 2 - v.sx) * v.z, (wp[1] - box * 0.78 - v.sy) * v.z, box * v.z, box * v.z);
      // mist: two sheets drifting at their own pace, and thicker with distance up the screen
      const still = gentle() || this.attend;
      this.drift = (this.drift || 0) + (still ? 0 : dt);
      world.mist.forEach((m, i) => {
        const k = m.width / world.W, off = (i ? Math.cos(this.drift / 31) : Math.sin(this.drift / 47)) * (i ? 3.2 : 2) * world.S;
        sc.drawImage(m, (v.sx + off) * k, v.sy * k, v.sw * k, v.sh * k, 0, 0, W * dpr, Ht * dpr);
      });
      const g = sc.createLinearGradient(0, 0, 0, Ht * dpr * 0.5); g.addColorStop(0, 'rgba(206,212,208,0.46)'); g.addColorStop(1, 'rgba(206,212,208,0)');
      sc.fillStyle = g; sc.fillRect(0, 0, W * dpr, Ht * dpr * 0.5);
      // pulled far back, the painting ends: this is where the zoom to the island and the chart takes over
      if (this.zoom < 0.74) { sc.fillStyle = 'rgba(214,218,212,' + smooth(0.74, 0.62, this.zoom) * 0.5 + ')'; sc.fillRect(0, 0, W * dpr, Ht * dpr); }
      sc.setTransform(dpr, 0, 0, dpr, 0, 0);
      drawAttend(this.attend, dt, 'wet');
      this.ringA = clamp((this.ringA == null ? 0.85 : this.ringA) + (me.moving ? -dt * 1.4 : dt * 0.7), 0.32, 0.85);
      drawRing(leafOpen ? 0 : this.ringA * smooth(0.64, 0.8, this.zoom));     // the ring goes as the ground falls away
    },
    tap(x, y) {
      const w = this.toWorld(x, y), h = houseAt(w[0], w[1]);
      if (h && h.door) { me.tx = h.door[0]; me.ty = h.door[1]; me.enter = h; if (h === world.homeHouse) { me.tx = h.cx; me.ty = h.cy; } }
      else if (!h) { me.tx = clamp(w[0], world.CX - world.RX + 1, world.CX + world.RX - 1); me.ty = clamp(w[1], world.CY - world.RY + 1, world.CY + world.RY - 1); me.enter = null; }
    },
    hold(x, y) { me.tx = me.x; me.ty = me.y; this.attend = { x, y, t: 0, thing: 'place' }; },
    release() { this.attend = null; },
    pinch(k) {
      this.zoom = clamp(this.zoom * k, Math.max(0.62, W / (VIEW * 2 * world.RX) * 1.03), 1.5);
      if (this.zoom <= 0.63) say('From here the ground falls away to the island and the chart. <i>That passage is being built apart from this prototype.</i>', 6);
    }
  };

  // Attending: nothing is added to the picture. The edges of sight draw in, the world goes still, and the place
  // itself answers (here: the ground darkening as it takes the damp; at the hearth, the room closing round the fire).
  function drawAttend(a, dt, kind) {
    if (!a) return;
    if (!STILL) a.t += dt;
    const k = smooth(0, 3.2, a.t);
    if (kind === 'wet') {
      const grow = 22 + 44 * smooth(0, 7, a.t), sp = soft('wet', 200, 200, 4, (x) => {
        wash(x, 100, 100, 74, '#1a1712', 'wet', { alpha: 0.13, sy: 0.72, rough: 0.55, layers: 3 });
        wash(x, 106, 102, 44, '#15130f', 'wet2', { alpha: 0.12, sy: 0.7, rough: 0.55, layers: 2 });
      });
      mk.save(); mk.globalAlpha = smooth(0, 1.6, a.t); mk.imageSmoothingQuality = 'high';
      mk.drawImage(sp, a.x - grow * 1.28, a.y - grow * 1.28, grow * 2.56, grow * 2.56); mk.restore();
    }
    const g = mk.createRadialGradient(a.x, a.y, Math.min(W, Ht) * lerp(0.5, 0.2, k), a.x, a.y, Math.max(W, Ht) * lerp(1.1, 0.74, k));
    g.addColorStop(0, 'rgba(6,6,7,0)'); g.addColorStop(1, 'rgba(6,6,7,' + (0.66 * k) + ')');
    mk.fillStyle = g; mk.fillRect(0, 0, W, Ht);
    // the tick in the hand tightens as the place nears its limit (where the phone can do it)
    if (!STILL && set.tick !== 'off' && navigator.vibrate) { a.next = a.next || 0; if (a.t > a.next) { navigator.vibrate(set.tick === 'soft' ? 6 : 12); a.next = a.t + lerp(0.9, 0.22, smooth(0, 9, a.t)); } }
  }

  // ===== written pages: how to touch the world, and settings
  function backBar(from) { const b = el('div', 'back'); b.appendChild(act(from === 'indoors' ? 'Back to your hearth' : 'Back to the lane', () => go(from, {}))); return b; }
  screens.touch = {
    enter(o) {
      document.body.classList.add('onpage', 'written'); page.hidden = false; const from = o.from || 'outdoors';
      const outer = page, scroll = el('div', 'scroll'); outer.appendChild(scroll);
      { const page = scroll;
      page.appendChild(el('h1', '', 'How to touch the world'));
      const P = (t) => page.appendChild(el('p', '', t));
      page.lastChild.style.marginBottom = '0.7em';
      P('Touch where you would go, and you walk there. Touch farther off and you go quicker.');
      P('Touch a thing and stay with it, and you attend to it. That is all magic is, here. What you attend to changes: watch the thing itself, for nothing else will tell you.');
      P('Move the finger slowly and you tend. Move it fast and you force.');
      P('Trace along what is already there, a slope, a crack, the line of a wall, to turn a thing that way.');
      P('Draw two fingers together and the ground falls away: the lane, the village, the island, and at last the chart. Spread them to come back down. With one hand, touch twice and on the second touch slide.');
      P('Indoors you see with your own eyes. Slide a finger to look about. Touch the door to go out.');
      P('The ring in the corner is the only sign the game keeps. Touch it for what is on your mind.');
      }
      outer.appendChild(backBar(from));
      note('PROTOTYPE · a written page');
    },
    frame() { sc.setTransform(1, 0, 0, 1, 0, 0); sc.drawImage(paperFull(), 0, 0); }
  };
  screens.settings = {
    enter(o) {
      document.body.classList.add('onpage', 'written'); page.hidden = false; const from = o.from || Q.get('from') || 'outdoors';
      const outer = page, scroll = el('div', 'scroll'); outer.appendChild(scroll);
      const again = () => { save(); const top = scroll.scrollTop; go('settings', { from }, true); page.firstChild.scrollTop = top; };
      { const page = scroll;
      const ch = (label, key, values, labels) => page.appendChild(choice(label, values, () => set[key], v => { set[key] = v; again(); }, labels));
      page.appendChild(el('h1', '', 'Settings'));
      page.appendChild(el('p', 'note', 'Nothing here changes the island. It changes only how the game is shown to you and how it is held.'));
      page.appendChild(el('h2', '', 'Reading'));
      const sz = choice('Size of the words', [0, 1, 2, 3], () => set.size, v => { set.size = v; again(); }, ['small', 'as printed', 'large', 'largest']);
      sz.querySelectorAll('.opt').forEach((b, i) => { b.style.fontSize = [14, 17, 21, 25][i] + 'px'; });
      page.appendChild(sz);
      ch('Letters', 'letters', ['old', 'plain'], ['old type', 'plain letters']);
      ch('Ground under words laid over the world', 'ground', ['light', 'firm']);
      page.appendChild(el('h2', '', 'Movement'));
      ch('Motion', 'motion', ['full', 'gentle']);
      page.appendChild(el('p', 'note', 'Gentle: the mist holds still, the view moves in plain steps, and nothing drifts or is drawn while you watch.'));
      ch('Your finger is read', 'steady', ['as it is', 'steadied']);
      page.appendChild(el('p', 'note', 'Steadied: a trembling or hurried finger is taken as a slow one, and a touch need not be held perfectly still.'));
      page.appendChild(el('h2', '', 'The hand you hold it in'));
      ch('The ring sits by your', 'hand', ['left', 'right'], ['left thumb', 'right thumb']);
      ch('The ring is', 'ring', ['shown', 'hidden']);
      page.appendChild(el('p', 'note', 'Hidden: rest two fingers on the glass and the leaf comes up.'));
      page.appendChild(el('h2', '', 'Touch and sound'));
      ch('The tick in the hand', 'tick', ['off', 'soft', 'full']);
      ch('Sound', 'sound', ['off', 'quiet', 'full']);
      page.appendChild(el('p', 'note', 'Whatever the hand is told is also shown, and whatever is heard is also seen. No part of the game needs sound.'));
      page.appendChild(el('h2', '', 'The sky'));
      page.appendChild(el('p', '', 'The hour and the weather are those outside your own door.'));
      ch('Nights are', 'nights', ['dark as they are', 'lighter, so I can see']);
      page.appendChild(el('h2', '', 'Your home'));
      page.appendChild(el('p', '', 'The island was made from the streets round one place. That place is kept on this phone and nowhere else.'));
      page.appendChild(act('Make the island again from the same streets', () => go('loading', {}), true));
      page.appendChild(act('Begin from another place', () => go('launch', { other: true }), true));
      page.appendChild(act('Forget this place, and the island with it', () => go('launch', {}), true));
      page.appendChild(el('h2', '', 'Owed'));
      page.appendChild(el('p', 'note', 'Streets and footprints © OpenStreetMap contributors. The old type is the Fell Types, digitally reproduced by Igino Marini (www.iginomarini.com). The plain letters are Atkinson Hyperlegible, from the Braille Institute.'));
      }
      outer.appendChild(backBar(from));
      if (Q.has('scroll')) scroll.scrollTop = +Q.get('scroll');
      note('PROTOTYPE · settings · every choice here works in the prototype except tick, sound and nights');
    },
    frame() { sc.setTransform(1, 0, 0, 1, 0, 0); sc.drawImage(paperFull(), 0, 0); }
  };

  // ---------- touch, read the same way on every screen
  // a short touch walks or opens; a touch that stays attends; a moving touch looks about; two fingers draw back
  const pts = new Map(); let down = null, holdTimer = 0, holding = false, pinch0 = 0, lastTap = 0, oneZoom = false;
  const local = (e) => { const r = stage.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; };
  sceneCv.addEventListener('pointerdown', (e) => {
    if (leafOpen) { closeLeaf(); return; }
    sceneCv.setPointerCapture(e.pointerId);
    const p = local(e); pts.set(e.pointerId, p);
    if (pts.size === 2) { clearTimeout(holdTimer); if (holding) { holding = false; screens[cur].release && screens[cur].release(); } const a = [...pts.values()]; pinch0 = Math.hypot(a[0][0] - a[1][0], a[0][1] - a[1][1]); down = null; return; }
    const now = performance.now();
    oneZoom = now - lastTap < 320;      // touch twice, slide on the second: the one-handed way to draw back
    down = { x: p[0], y: p[1], t: now, moved: false };
    const slack = set.steady === 'steadied' ? 22 : 9;
    down.slack = slack;
    holdTimer = setTimeout(() => { if (down && !down.moved && screens[cur].hold) { holding = true; screens[cur].hold(down.x, down.y); } }, set.steady === 'steadied' ? 520 : 380);
  });
  sceneCv.addEventListener('pointermove', (e) => {
    if (!pts.has(e.pointerId)) return;
    const p = local(e), was = pts.get(e.pointerId); pts.set(e.pointerId, p);
    if (pts.size === 2) { const a = [...pts.values()], d = Math.hypot(a[0][0] - a[1][0], a[0][1] - a[1][1]); if (pinch0 && screens[cur].pinch) screens[cur].pinch(d / pinch0); pinch0 = d; return; }
    if (!down) return;
    if (Math.hypot(p[0] - down.x, p[1] - down.y) > down.slack) { down.moved = true; clearTimeout(holdTimer); }
    if (holding) { const s = screens[cur]; if (s.attend) { s.attend.x = p[0]; s.attend.y = p[1]; } return; }
    if (down.moved) { if (oneZoom && screens[cur].pinch) screens[cur].pinch(1 + (p[1] - was[1]) * 0.006); else if (screens[cur].drag) screens[cur].drag(p[0] - was[0], p[1] - was[1]); }
  });
  const up = (e) => {
    pts.delete(e.pointerId); clearTimeout(holdTimer);
    if (holding) { holding = false; screens[cur].release && screens[cur].release(); down = null; return; }
    if (down && !down.moved && performance.now() - down.t < 380 && screens[cur].tap) { lastTap = performance.now(); screens[cur].tap(down.x, down.y); }
    down = null;
  };
  sceneCv.addEventListener('pointerup', up); sceneCv.addEventListener('pointercancel', up);
  sceneCv.addEventListener('wheel', (e) => { e.preventDefault(); if (screens[cur].pinch) screens[cur].pinch(e.deltaY > 0 ? 0.94 : 1.06); }, { passive: false });
  window.addEventListener('keydown', (e) => { if (e.key === 'Escape') closeLeaf(); });

  // ---------- the loop
  let last = performance.now();
  function frame(now) {
    const dt = Math.min(0.1, (now - last) / 1000); last = now;
    const time = STILL ? 3.1 : (now - T0) / 1000;
    mk.setTransform(dpr, 0, 0, dpr, 0, 0); mk.clearRect(0, 0, W, Ht);
    const s = screens[cur];
    if (holding && s.held && s.attend) s.held(s.attend.t);
    s.frame(now, dt, time);
    if (leafOpen) { mk.fillStyle = 'rgba(8,8,8,0.34)'; mk.fillRect(0, 0, W, Ht); }
    drawSayShade(now, dt);
    window.__ready = true;
    requestAnimationFrame(frame);
  }

  window.__tekton = { get screen() { return cur; }, me, get loadT() { return loadT; }, get leafOpen() { return leafOpen; }, get set() { return set; }, get attending() { return !!(screens[cur] && screens[cur].attend); } };   // for review scripts
  applySet();
  window.addEventListener('resize', resize);
  const first = Q.get('screen') || 'launch';
  (document.fonts && document.fonts.load ? Promise.all(['17px Fell', 'italic 17px Fell', '34px "Fell Large"', 'italic 22px "Fell Large"', '17px Plain'].map(f => document.fonts.load(f))) : Promise.resolve()).catch(() => 0).then(() => {
    resize(); go(screens[first] ? first : 'launch', {}); requestAnimationFrame(frame);
  });
})();
