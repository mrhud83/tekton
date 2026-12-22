// Tekton interface prototype: the screens, the few words and how touch is read.
// Address a screen directly for review:  index.html?screen=loading&t=0.6&still=1
//   screen = launch | loading | figure | indoors | outdoors | settings | adrift (adrift=0..1)
//   t (how much of the island is made, 0..1), open (how far the smoke has parted), poem=0..5, line=0..3,
//   still=1 (freeze time), ask=1, else=1, fail=1, leaf=1, say=hint, attend=1, zoom=0.7, secs=40,
//   size=0..3, letters=plain, motion=gentle, hand=left, notes=1 (show the prototype's own notes)
(function () {
  'use strict';
  const H = window.Hand, { noise, fbm, lerp, clamp, smooth, wash, blobPts, ring, pen } = H;
  const Q = new URLSearchParams(location.search);
  const $ = (id) => document.getElementById(id);
  const stage = $('stage'), sceneCv = $('scene'), smokeCv = $('smoke'), marksCv = $('marks'), page = $('page'), sayEl = $('say'), leaf = $('leaf'), ringBtn = $('ringbtn'), proto = $('proto'), statusEl = $('status');
  const sc = sceneCv.getContext('2d'), mk = marksCv.getContext('2d');
  const STILL = Q.get('still') === '1';
  const reduceMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const MIST = '#f1ead8';
  // the clock: the real one, or (step=1) one that a review script moves by hand, so a film of it can be made frame by frame
  const STEP = Q.get('step') === '1'; let stepMs = 1000;
  const nowMs = () => STEP ? stepMs : performance.now();

  // ---------- what the player has set
  const SET_DEFAULT = { size: 1, letters: 'old', motion: reduceMotion ? 'gentle' : 'full', steady: 'quick', hand: 'right', tick: 'soft', sound: 'quiet', nights: 'true' };
  let set = Object.assign({}, SET_DEFAULT), look = Object.assign({}, window.Figures.DEFAULT), seen = {};
  try { Object.assign(set, JSON.parse(localStorage.getItem('tekton-ui-set') || '{}')); Object.assign(look, JSON.parse(localStorage.getItem('tekton-ui-look') || '{}')); seen = JSON.parse(localStorage.getItem('tekton-ui-seen') || '{}'); } catch (e) { /* private mode */ }
  for (const k of Object.keys(set)) if (!(k in SET_DEFAULT) || (k !== 'size' && typeof set[k] !== 'string')) delete set[k];
  set = Object.assign({}, SET_DEFAULT, set);
  for (const k of Object.keys(SET_DEFAULT)) if (Q.has(k)) set[k] = k === 'size' ? +Q.get(k) : Q.get(k);
  for (const k of Object.keys(window.Figures.DEFAULT)) if (Q.has(k)) look[k] = +Q.get(k);
  const save = () => { try { localStorage.setItem('tekton-ui-set', JSON.stringify(set)); localStorage.setItem('tekton-ui-look', JSON.stringify(look)); localStorage.setItem('tekton-ui-seen', JSON.stringify(seen)); } catch (e) { /* */ } };
  const gentle = () => set.motion === 'gentle';
  function applySet() {
    const c = document.body.classList;
    document.documentElement.style.setProperty('--k', [0.88, 1, 1.2, 1.42][set.size] || 1);
    c.toggle('plain', set.letters === 'plain'); c.toggle('old', set.letters !== 'plain');
    c.toggle('gentle', gentle()); c.toggle('left', set.hand === 'left'); c.toggle('still', STILL);
  }

  // ---------- the stage: a phone, upright unless asked otherwise
  let W = 393, Ht = 852, dpr = Math.min(3, window.devicePixelRatio || 1);
  function resize() {
    const vw = window.innerWidth, vh = window.innerHeight, small = vw <= 940 && vh <= 940;
    if (small) { W = vw; Ht = vh; } else if (Q.get('land') === '1') { W = 852; Ht = 393; } else { W = 393; Ht = 852; }
    stage.style.width = W + 'px'; stage.style.height = Ht + 'px';
    stage.style.left = Math.round((vw - W) / 2) + 'px'; stage.style.top = Math.round((vh - Ht) / 2) + 'px';
    for (const c of [sceneCv, marksCv]) { c.width = Math.round(W * dpr); c.height = Math.round(Ht * dpr); }
    smokeCv.width = Math.round(W * smokeScale); smokeCv.height = Math.round(Ht * smokeScale);     // smoke has no fine detail: one sample a point is plenty
    document.body.classList.toggle('landscape', W > Ht);
    cache = {};
    if (cur) go(cur, curOpts, true);
  }
  let cache = {};
  const once = (key, make) => cache[key] || (cache[key] = make());

  // ---------- the smoke: behind the first page, the making of the island, and settings
  let smoke = null, smokeErr = '';
  try { smoke = window.Smoke.make(smokeCv); if (!smoke) smokeErr = 'no WebGL'; } catch (e) { smokeErr = String(e.message || e); }
  const clock0 = nowMs();
  let smokeShown = false, smokeScale = 1, slow = 0;
  // if the phone cannot keep up, the smoke is made coarser, never slower: it is soft enough not to show
  function smokePace(dt) {
    if (STILL || STEP || !smokeShown) return;
    slow = dt > 0.034 ? slow + 1 : Math.max(0, slow - 2);
    if (slow > 40 && smokeScale > 0.4) { smokeScale *= 0.7; slow = 0; smokeCv.width = Math.round(W * smokeScale); smokeCv.height = Math.round(Ht * smokeScale); }
  }
  function drawSmoke(made, open, fire, island) {
    smokeShown = true; smokeCv.style.display = 'block';
    if (!smoke) { smokeCv.style.background = '#0b0a0a'; smokeCv.style.opacity = 1 - open; return; }     // without WebGL: plain dark, and it still parts
    const time = STILL ? 31 + made * 22 : gentle() ? 31 : 12 + (nowMs() - clock0) / 1000;
    smoke.draw({ time, made, open, plain: gentle(), fire: fire || [0.5, 0.4], seed: 0.37, island });
  }

  // ---------- small things made by hand for the pages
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
  // a dab of pigment; ringed by hand when chosen
  function dab(c, seed, on) {
    const col = 'rgb(' + c.join(',') + ')', p = (r, sd, rough) => { const b = blobPts(22, 22, r, sd, rough, 18); let d = 'M' + ((b[17][0] + b[0][0]) / 2).toFixed(1) + ' ' + ((b[17][1] + b[0][1]) / 2).toFixed(1); for (let i = 0; i < 18; i++) { const a = b[i], n = b[(i + 1) % 18]; d += ' Q' + a[0].toFixed(1) + ' ' + a[1].toFixed(1) + ' ' + ((a[0] + n[0]) / 2).toFixed(1) + ' ' + ((a[1] + n[1]) / 2).toFixed(1); } return d + 'Z'; };
    let svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 44 44"><path d="' + p(11.5, seed, 0.3) + '" fill="' + col + '" opacity="0.75"/><path d="' + p(9.6, seed + 'b', 0.36) + '" fill="' + col + '" opacity="0.8"/>';
    if (on) {
      const s = H.hash(seed) % 599; let d = '';
      for (let i = 0; i <= 30; i++) { const t = i / 30, a = -2 + t * 6.7, rr = 17 * (1 + (fbm(t * 2 + s, 2, s, 2) - 0.5) * 0.16 + t * 0.05); d += (i ? ' L' : 'M') + (22 + Math.cos(a) * rr).toFixed(1) + ' ' + (22 + Math.sin(a) * rr * 0.94).toFixed(1); }
      svg += '<path d="' + d + '" fill="none" stroke="' + MIST + '" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"/>';
    }
    return svgUrl(svg + '</svg>');
  }
  function el(tag, cls, html) { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e; }
  function act(text, fn, second) { const b = el('button', 'act' + (second ? ' second' : ''), text); if (!second) b.style.backgroundImage = underline(text, MIST); b.addEventListener('click', fn); return b; }
  // a row to choose in. `show(button, value, i)` may put a picture in the button in place of a word.
  function choice(label, values, get, put, labels, show) {
    const row = el('div', 'row'); row.setAttribute('role', 'radiogroup'); row.setAttribute('aria-label', label);
    values.forEach((v, i) => {
      const b = el('button', 'opt', show ? '' : labels[i]); b.setAttribute('role', 'radio'); b.setAttribute('aria-label', labels[i]);
      if (show) show(b, v, i);
      const paint = () => { const on = get() === v; b.classList.toggle('on', on); b.setAttribute('aria-checked', on); b.style.backgroundImage = on ? underline(label + v, MIST) : 'none'; };
      b.addEventListener('click', () => { put(v); row.querySelectorAll('.opt').forEach(o => o.paint()); });
      b.paint = paint; paint(); row.appendChild(b);
    });
    return row;
  }
  function dabs(label, list, get, put) {
    const row = el('div', 'row dabs'); row.setAttribute('role', 'radiogroup'); row.setAttribute('aria-label', label);
    list.forEach((it, i) => {
      const b = el('button', 'dab'); b.setAttribute('role', 'radio'); b.setAttribute('aria-label', label + (it[0] ? ': ' + it[0] : ' ' + (i + 1) + ' of ' + list.length));
      const paint = () => { b.style.backgroundImage = dab(it[1], label + i, get() === i); b.setAttribute('aria-checked', get() === i); };
      b.addEventListener('click', () => { put(i); row.querySelectorAll('.dab').forEach(o => o.paint()); });
      b.paint = paint; paint(); row.appendChild(b);
    });
    return row;
  }
  // something soft, painted small once and kept: drawn up large it has the edges a blur would give
  function soft(key, w, h, q, paint) {
    return once('soft:' + key, () => { const c = el('canvas'); c.width = Math.ceil(w / q); c.height = Math.ceil(h / q); const x = c.getContext('2d'); x.scale(1 / q, 1 / q); paint(x, w, h); return c; });
  }

  // ---------- the one thing ever said over the world: a hint of a few words, once
  let sayText = '', sayUntil = 0, sayShade = 0;
  function say(html, seconds) {
    if (!html) { sayEl.classList.remove('on'); sayUntil = 0; return; }
    sayText = html; sayEl.innerHTML = html; sayEl.classList.add('on');
    sayUntil = STILL ? 0 : nowMs() + (seconds || 6) * 1000;
  }
  function drawSayShade(now, dt) {
    const on = sayEl.classList.contains('on');
    if (sayUntil && now > sayUntil) say('');
    sayShade = STILL || gentle() ? (on ? 1 : 0) : clamp(sayShade + (on ? dt : -dt) / 1.2, 0, 1);
    if (sayShade <= 0.01 || !sayText) return;
    const r = sayEl.getBoundingClientRect(), s = stage.getBoundingClientRect();
    const rg = document.createRange(); rg.selectNodeContents(sayEl); const rr = rg.getBoundingClientRect();
    const cx = (rr.left + rr.right) / 2 - s.left, cy = (r.top + r.bottom) / 2 - s.top;
    const bw = rr.width * 1.7 + 120, bh = r.height * 2.1 + 150;
    const sp = soft('shade' + sayText.length + Math.round(bw) + 'x' + Math.round(bh), bw, bh, 8, (x, w2, h2) => {
      const rx = w2 * 0.33, ry = h2 * 0.3;
      wash(x, w2 / 2, h2 / 2, rx, '#0b0a09', 'shade' + sayText.length, { alpha: 0.13, sy: ry / rx, rough: 0.2, layers: 3 });
      wash(x, w2 / 2, h2 / 2, rx * 0.74, '#0b0a09', 'shade2' + sayText.length, { alpha: 0.07, sy: ry / rx, rough: 0.26, layers: 2 });
    });
    mk.save(); mk.globalAlpha = sayShade; mk.imageSmoothingQuality = 'high'; mk.drawImage(sp, cx - bw / 2, cy - bh / 2, bw, bh); mk.restore();
  }

  // ---------- the ring, and the three words behind it
  const ringAt = () => [set.hand === 'left' ? 38 : W - 38, Ht - 50];
  function drawRing(alpha) {
    if (alpha <= 0.01) return;
    const [x, y] = ringAt();
    ring(mk, x + 0.8, y + 1, 12, { color: '#0c0a08', w: 3.4, alpha: 0.4 * alpha, seed: 'the-ring' });
    ring(mk, x, y, 12, { color: MIST, w: 1.7, alpha: 0.86 * alpha, seed: 'the-ring' });
  }
  let leafOpen = false;
  function openLeaf() {
    leafOpen = true; leaf.hidden = false; leaf.innerHTML = '';
    leaf.appendChild(act('Chart', () => { const from = cur; closeLeaf(); go('adrift', { from }); }, true));
    leaf.appendChild(act('Figure', () => { const from = cur; closeLeaf(); go('figure', { next: from }); }, true));
    leaf.appendChild(act('Settings', () => { const from = cur; closeLeaf(); go('settings', { from }); }, true));
  }
  function closeLeaf() { leafOpen = false; leaf.hidden = true; }
  function drawLeafShade() {      // the world dims, most where the words are
    const [x, y] = ringAt();
    mk.fillStyle = 'rgba(6,6,6,0.3)'; mk.fillRect(0, 0, W, Ht);
    const g = mk.createRadialGradient(x, y - 70, 10, x, y - 70, 330);
    g.addColorStop(0, 'rgba(6,6,6,0.62)'); g.addColorStop(1, 'rgba(6,6,6,0)');
    mk.fillStyle = g; mk.fillRect(0, 0, W, Ht);
  }
  ringBtn.addEventListener('click', (e) => { e.stopPropagation(); leafOpen ? closeLeaf() : openLeaf(); });

  // ---------- screens
  let cur = null, curOpts = {}, T0 = nowMs();
  const screens = {};
  function note(t) { proto.textContent = Q.get('notes') === '1' ? t : ''; }
  function go(name, opts, same) {
    if (cur && screens[cur].leave && !same) screens[cur].leave();
    cur = name; curOpts = opts || {};
    closeLeaf(); if (!same) say('');
    page.hidden = true; page.innerHTML = ''; page.scrollTop = 0;
    document.body.className = '';
    applySet();
    document.body.classList.add(name); document.body.classList.toggle('landscape', W > Ht);
    T0 = nowMs();
    screens[name].enter(curOpts);
  }

  // ===== first launch: the name, one line, one thing to do
  const PRIVACY = 'The map is asked only for your neighbourhood. Where you stand stays on this phone.';
  screens.launch = {
    enter(o) {
      document.body.classList.add('onpage'); page.hidden = false;
      page.appendChild(el('h1', '', 'Tekton'));
      page.appendChild(el('p', 'lead', 'An island in the shape of your own streets.'));
      const ask = () => {
        // The question itself is the phone's own. Its one sentence of ours is the whole of the privacy note.
        const a = el('div', 'sysalert'); a.setAttribute('role', 'alertdialog'); a.setAttribute('aria-label', 'Allow Tekton to use your location?');
        a.appendChild(el('b', '', 'Allow “Tekton” to use your location?')); a.appendChild(el('span', '', PRIVACY));
        for (const t of ['Allow Once', 'Allow While Using App', 'Don’t Allow']) { const b = el('button', '', t); b.addEventListener('click', () => { a.remove(); if (t !== 'Don’t Allow') { loadT = 0; go('loading', {}); } }); a.appendChild(b); }
        stage.appendChild(a); this.alert = a;
      };
      page.appendChild(act('Begin here', ask));
      const other = el('div', 'elsewhere'); other.hidden = !(o.other || Q.get('else') === '1');
      for (const n of ['north', 'east']) { const i = el('input'); i.type = 'text'; i.inputMode = 'decimal'; i.placeholder = n; i.setAttribute('aria-label', 'Degrees ' + n); other.appendChild(i); }
      other.appendChild(act('Begin', () => { loadT = 0; go('loading', {}); }));
      page.appendChild(act('Begin elsewhere', () => { other.hidden = !other.hidden; }, true));
      page.appendChild(other);
      if (Q.get('ask') === '1') ask();
      note('PROTOTYPE · the alert stands in for the phone’s own · any place given here makes the Old Town sample');
    },
    leave() { if (this.alert) this.alert.remove(); },
    frame() { sc.setTransform(1, 0, 0, 1, 0, 0); sc.fillStyle = '#060606'; sc.fillRect(0, 0, sceneCv.width, sceneCv.height); drawSmoke(0, 0); }
  };

  // ===== the making of the island: smoke, the island gathering in it, and a few lines about waking
  let loadT = Q.has('t') ? +Q.get('t') : 0, loadRun = false, opening = Q.has('open') ? +Q.get('open') : 0;
  const LOAD_SECONDS = +Q.get('secs') || 40;   // acted. The real build takes minutes and reports its own progress.
  const OPEN_SECONDS = 8;
  const STATUS = [[0, 'The island is being made.'], [0.3, 'The mountain has come.'], [0.6, 'The shore has come.'], [0.85, 'Nearly made.'], [1, 'The island is made. You are waking by your fire.']];
  screens.loading = {
    enter(o) {
      document.body.classList.add('onpage'); page.hidden = false;
      this.fail = Q.get('fail') === '1' || o.fail;
      room = once('room', () => window.Indoors.build(W, Ht, dpr));
      const P = window.Smoke.POEMS;
      this.poemIx = Q.has('poem') ? +Q.get('poem') % P.length : (seen.poem = ((seen.poem == null ? Math.floor(Math.random() * P.length) : seen.poem + 1) % P.length));
      save();
      const poem = el('div'); poem.id = 'poem';
      this.lines = P[this.poemIx].map(t => poem.appendChild(el('p', '', t)));
      page.appendChild(poem);
      this.failEl = el('div', 'failed'); this.failEl.hidden = true;
      this.failEl.appendChild(el('p', '', 'The map cannot be reached.'));
      this.failEl.appendChild(act('Try again', () => { this.fail = false; this.failEl.hidden = true; poem.hidden = false; loadRun = true; }));
      page.appendChild(this.failEl);
      this.credit = page.appendChild(el('p', 'credit', '© OpenStreetMap contributors'));
      this.said = '';
      if (!STILL && !Q.has('open')) opening = 0;
      if (!STILL && loadT >= 1 && !Q.has('t')) loadT = 0;
      loadRun = !STILL && !this.fail;
      note('PROTOTYPE · the island here is the same each time; in the game it is the one being made · the clock is acted (' + LOAD_SECONDS + ' s)');
    },
    leave() { smokeCv.style.display = 'none'; statusEl.textContent = ''; },
    frame(now, dt, time) {
      if (loadRun && loadT < 1) loadT = Math.min(1, loadT + dt / LOAD_SECONDS);
      const made = this.fail ? Math.min(loadT || 0.31, 0.31) : loadT;
      if (made >= 1 && !STILL) opening = Math.min(1, opening + dt / OPEN_SECONDS);
      // what is behind the smoke: the room you wake in
      if (opening > 0) screens.indoors.paint(time, dt); else { sc.setTransform(1, 0, 0, 1, 0, 0); sc.fillStyle = '#060606'; sc.fillRect(0, 0, sceneCv.width, sceneCv.height); }
      const pan = screens.indoors.restPan();
      drawSmoke(made, opening, [(room.hearth[0] - pan) / W, 1 - (room.hearth[1] - 40) / Ht]);
      // the lines come one at a time, each as far through the making as it is through the poem
      const n = this.lines.length, slot = 0.82 / n, only = Q.has('line') ? +Q.get('line') : -1;
      this.lines.forEach((p, i) => {
        const a = 0.07 + i * slot, on = !this.fail && (only >= 0 ? i === only : made >= a && (made < a + slot * 0.86 || (i === n - 1 && opening < 0.12)));
        // each line gathers out of the smoke and goes back into it: slowly, and by fading only when motion is gentle
        p.v = STILL ? +on : clamp((p.v || 0) + (on ? dt / 3.4 : -dt / 4.2), 0, 1);
        const v = smooth(0, 1, p.v);
        p.style.opacity = v; p.setAttribute('aria-hidden', !on);
        if (!gentle()) { p.style.filter = v > 0.995 ? 'none' : 'blur(' + ((1 - v) * 7).toFixed(2) + 'px)'; p.style.transform = on ? 'none' : 'translateY(' + (-(1 - v) * 12).toFixed(1) + 'px)'; }
      });
      if (this.fail && this.failEl.hidden) { this.failEl.hidden = false; }
      this.credit.style.opacity = 1 - smooth(0.05, 0.3, opening);
      const st = this.fail ? 'The map cannot be reached.' : STATUS.filter(s => made >= s[0]).pop()[1];
      if (st !== this.said) { this.said = st; statusEl.textContent = st; }
      if (opening >= 1) go('indoors', { woke: true });
    }
  };

  // ===== choosing your figure: a dark shape in your own doorway, and the choices shown, not named
  screens.figure = {
    enter(o) {
      document.body.classList.add('onpage'); page.hidden = false;
      this.next = o.next || Q.get('next') || 'indoors';
      const C = window.Figures.CHOICES, again = () => { save(); go('figure', curOpts, true); };
      const pick = el('div'); pick.id = 'pick';
      const thumbs = (part, key, size) => (b, v) => { const c = window.Figures.thumb(part, Object.assign({}, look, { [key]: v }), size, dpr); c.style.width = c.style.height = size + 'px'; b.appendChild(c); };
      pick.appendChild(choice('Girl or boy', [0, 1], () => look.who, v => { look.who = v; again(); }, C.who));
      pick.appendChild(choice('Hair', [0, 1, 2, 3], () => look.hair, v => { look.hair = v; again(); }, C.hair, thumbs('hair', 'hair', 44)));
      pick.appendChild(dabs('Hair colour', C.hairC, () => look.hairC, v => { look.hairC = v; again(); }));
      pick.appendChild(choice('Clothes', [0, 1, 2, 3], () => look.clothes, v => { look.clothes = v; again(); }, C.clothes, thumbs('clothes', 'clothes', 58)));
      pick.appendChild(dabs('Dye', C.clothC, () => look.clothC, v => { look.clothC = v; again(); }));
      pick.appendChild(dabs('Skin', C.skinC, () => look.skinC, v => { look.skinC = v; again(); }));
      pick.appendChild(act(this.next === 'outdoors' ? 'Go out' : 'Done', () => { seen.figure = 1; save(); go(this.next, this.next === 'outdoors' ? { fromDoor: true } : {}); }));
      page.appendChild(pick);
      const side = W > Ht;
      this.box = side ? { cx: W * 0.27, top: Ht * 0.07, bottom: Ht * 0.83, half: Ht * 0.2 } : { cx: W * 0.5, top: Ht * 0.055, bottom: Ht * 0.5, half: W * 0.205 };
      this.dirty = true;
      note('PROTOTYPE · the figure is a placeholder shape, and says so by being only a shape');
    },
    frame() {
      if (!this.dirty) return; this.dirty = false;
      const b = this.box, side = W > Ht;
      sc.setTransform(1, 0, 0, 1, 0, 0);
      sc.drawImage(once('doorway', () => window.Figures.doorway(W, Ht, dpr, b, side ? 1 : -1)), 0, 0);
      sc.setTransform(dpr, 0, 0, dpr, 0, 0);
      const T = (b.bottom - b.top) * 0.8;
      wash(sc, b.cx + T * 0.05, b.bottom + T * 0.035, T * 0.16, '#050505', 'stand-shadow', { alpha: 0.5, sy: 0.2, rough: 0.25 });
      window.Figures.stand(sc, b.cx, b.bottom + T * 0.012, T, look, side ? 1 : -1);
      // the floor under the choices goes down into the dark
      const g = side ? sc.createLinearGradient(W * 0.42, 0, W * 0.6, 0) : sc.createLinearGradient(0, Ht * 0.5, 0, Ht * 0.7);
      g.addColorStop(0, 'rgba(6,5,5,0)'); g.addColorStop(1, 'rgba(6,5,5,0.9)');
      sc.fillStyle = g; sc.fillRect(0, 0, W, Ht);
    }
  };

  // ===== indoors: through your own eyes. No words.
  let room = null, banked = 0;
  screens.indoors = {
    restPan() { return clamp(W > Ht ? (room.hearth[0] + room.door[0]) / 2 - W / 2 : room.hearth[0] - W * 0.2 + 26, 0, room.PW - W); },
    enter(o) {
      room = once('room', () => window.Indoors.build(W, Ht, dpr));
      this.pan = this.restPan();
      this.attend = Q.get('attend') === '1' ? { x: room.hearth[0] - this.pan, y: room.hearth[1] - 20, t: 4, thing: 'hearth' } : null;
      if (Q.has('banked')) banked = +Q.get('banked');
      if (Q.get('leaf') === '1') openLeaf();
      note('PROTOTYPE · indoors, first person · placeholder room painted in the browser');
    },
    paint(time, dt) {
      const pan = cur === 'indoors' ? this.pan : this.restPan();
      sc.setTransform(1, 0, 0, 1, 0, 0);
      sc.drawImage(room.canvas, Math.round(pan * dpr), 0, W * dpr, Ht * dpr, 0, 0, W * dpr, Ht * dpr);
      sc.setTransform(dpr, 0, 0, dpr, -pan * dpr, 0);
      window.Indoors.fire(sc, room, gentle() ? 3 : time, banked);
    },
    frame(now, dt, time) {
      if (this.attend && this.attend.thing === 'hearth' && !STILL) banked = Math.min(1, banked + dt / 14);
      this.paint(time, dt);
      drawAttend(this.attend, dt, 'warm');
      drawRing(leafOpen ? 0.9 : 0.8);
    },
    tap(x, y) {
      const px = x + this.pan;
      if (Math.abs(px - room.door[0]) < room.door[2] * 0.9 && Math.abs(y - room.door[1]) < room.door[3] * 0.6) return seen.figure ? go('outdoors', { fromDoor: true }) : go('figure', { next: 'outdoors' });
      if (Math.hypot(px - room.chest[0], y - room.chest[1]) < 60) return go('figure', { next: 'indoors' });
    },
    drag(dx) { this.pan = clamp(this.pan - dx, 0, room.PW - W); },
    hold(x, y) {
      const px = x + this.pan, near = Math.hypot(px - room.hearth[0], y - room.hearth[1]) < 120;
      this.attend = { x, y, t: 0, thing: near ? 'hearth' : 'place' };
    },
    release() { this.attend = null; }
  };

  // ===== outdoors: from above, your own figure walking, and nothing else on the screen
  let world = null;
  const VIEW = 24;       // points per metre at rest: about 16 m of lane across an upright phone
  const me = { x: 0, y: 0, tx: 0, ty: 0, heading: -Math.PI / 2, phase: 0, moving: false, enter: null };
  function inside(pts, x, y) { let c = false; for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) { const a = pts[i], b = pts[j]; if ((a[1] > y) !== (b[1] > y) && x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) + a[0]) c = !c; } return c; }
  const houseAt = (x, y) => world.houses.find(h => inside(h.pts, x, y));
  screens.outdoors = {
    minZoom() { return Math.max(0.62, W / (VIEW * 2 * world.RX) * 1.03); },
    enter(o) {
      world = once('world', () => window.Outdoors.build(VIEW * dpr));
      const hd = world.homeHouse.door || world.home;
      if (o.fromDoor || !this.placed) { me.x = hd[0]; me.y = hd[1] - 0.6; me.tx = me.x; me.ty = me.y; this.placed = true; }
      this.zoom = Q.has('zoom') ? +Q.get('zoom') : 1; this.cam = null; this.attend = null;
      const at = Q.get('at');
      if (at === 'baker' && world.baker) { me.x = world.baker.door[0] - 1.7; me.y = world.baker.door[1] - 1.3; me.heading = 0.6; }
      if (at === 'lane') { const d = world.homeHouse.door || world.home; me.x = d[0] + 3.2; me.y = d[1] - 4.4; me.heading = -0.7; me.phase = 1.1; }
      me.tx = me.x; me.ty = me.y;
      if (Q.get('walk') === '1') { me.moving = true; me.phase = 1.2; }
      if (Q.get('say') === 'hint') say('Touch and stay.');
      if (Q.get('attend') === '1') this.attend = { x: W * 0.55, y: Ht * 0.47, t: 5, thing: 'place' };
      if (Q.get('leaf') === '1') openLeaf();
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
    frame(now, dt, time) {
      // walk
      const dx = me.tx - me.x, dy = me.ty - me.y, dist = Math.hypot(dx, dy);
      if (dist > 0.08 && !STILL) {
        const speed = dist > 9 ? 3.4 : 1.5, step = Math.min(dist, speed * dt), nx = me.x + dx / dist * step, ny = me.y + dy / dist * step;
        const hit = houseAt(nx, ny);
        if (hit) { me.tx = me.x; me.ty = me.y; if (me.enter === hit && hit === world.homeHouse) { me.enter = null; return go('indoors', {}); } }
        else { me.x = nx; me.y = ny; me.heading = Math.atan2(dy, dx); me.phase += step * 4.2; me.moving = true; }
      } else if (!STILL) {
        // the one hint the game ever gives, the first time you come to a stop
        if (me.moving && !seen.hint) { seen.hint = 1; save(); say('Touch and stay.', 6); }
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
      drawRing(leafOpen ? 0.9 : this.ringA * smooth(0.64, 0.8, this.zoom));     // the ring goes as the ground falls away
    },
    tap(x, y) {
      const w = this.toWorld(x, y), h = houseAt(w[0], w[1]);
      if (h && h.door) { me.tx = h.door[0]; me.ty = h.door[1]; me.enter = h; if (h === world.homeHouse) { me.tx = h.cx; me.ty = h.cy; } }
      else if (!h) { me.tx = clamp(w[0], world.CX - world.RX + 1, world.CX + world.RX - 1); me.ty = clamp(w[1], world.CY - world.RY + 1, world.CY + world.RY - 1); me.enter = null; }
    },
    hold(x, y) { me.tx = me.x; me.ty = me.y; this.attend = { x, y, t: 0, thing: 'place' }; if (!seen.hint) { seen.hint = 1; save(); } },
    release() { this.attend = null; },
    pinch(k) { this.zoom = clamp(this.zoom * k, this.minZoom(), 1.5); }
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

  // ===== adrift: beyond the edge of your own world the chart goes to smoke. One line, and one way home.
  // ACTED. The chart and the travelling belong to the zoom helper, which will give `adrift` (0..1) and the
  // look-over-home call; here a finger dragged across the sheet stands in for travelling, and the sheet is a stand-in.
  let adrift = Q.has('adrift') ? +Q.get('adrift') : 0;
  const lookOverHome = () => { adrift = 0; go('outdoors', {}); screens.outdoors.zoom = screens.outdoors.minZoom(); };
  function buildChart() {
    const c = el('canvas'); c.width = Math.round(W * dpr); c.height = Math.round(Ht * dpr);
    const x = c.getContext('2d'); x.drawImage(H.paper(W, Ht, dpr, 'chart'), 0, 0); x.scale(dpr, dpr);
    const cx = W * 0.16, cy = Ht * 0.2, R = Math.min(W, Ht) * 0.34, coast = blobPts(cx, cy, R, 'coast', 0.5, 70).map((p, i) => [p[0] + (noise(i * 0.9, 2, 6) - 0.5) * 9, cy + (p[1] - cy) * 1.25 + (noise(i * 0.9, 7, 6) - 0.5) * 9]);
    wash(x, cx, cy, R * 0.9, '#8a7a5c', 'land', { alpha: 0.16, rough: 0.3 });
    pen(x, coast.concat([coast[0]]), { w: 1.5, color: '#2a1e15', seed: 'coastline', wobble: 0.9, dry: 0.4 });
    return c;
  }
  screens.adrift = {
    enter(o) {
      document.body.classList.add('onpage'); page.hidden = false;
      this.from = o.from || 'outdoors';
      this.words = el('div', 'failed');
      this.words.appendChild(el('p', '', 'You have drifted off course.<br>You might be lost.'));
      this.words.appendChild(act('Look over your home', lookOverHome));
      this.words.setAttribute('role', 'status');
      page.appendChild(this.words);
      this.v = STILL ? +(adrift > 0.5) : 0;
      note('PROTOTYPE · acted: the sheet stands in for the chart, a dragged finger for travelling');
    },
    leave() { smokeCv.style.display = 'none'; },
    frame(now, dt) {
      sc.setTransform(1, 0, 0, 1, 0, 0); sc.drawImage(once('chart', buildChart), 0, 0);
      // the smoke closes from the far edges; home is the last thing it leaves clear
      if (adrift > 0.02) drawSmoke(0.5, lerp(0.6, 0.2, smooth(0, 1, adrift)), [0.16, 0.8], 0);
      const on = adrift > 0.5;
      this.v = STILL || gentle() ? +on : clamp(this.v + (on ? dt / 2.2 : -dt / 1.2), 0, 1);
      this.words.style.opacity = smooth(0, 1, this.v); this.words.style.visibility = this.v > 0.01 ? 'visible' : 'hidden';
    },
    drag(dx, dy) { adrift = clamp(adrift + (dx + dy) / 420, 0, 1); },     // down and to the right is away from home; back again clears it
    tap() { if (adrift < 0.05) go(this.from, {}); }
  };

  // ===== settings: one short screen, on the smoke. A word, and what it can be.
  screens.settings = {
    enter(o) {
      document.body.classList.add('onpage'); page.hidden = false; const from = o.from || Q.get('from') || 'outdoors';
      const again = () => { save(); go('settings', { from }, true); };
      const rows = el('div'); rows.id = 'rows';
      const ch = (label, key, values, labels, show) => { rows.appendChild(el('span', 'what', label)); rows.appendChild(choice(label, values, () => set[key], v => { set[key] = v; again(); }, labels || values, show)); };
      ch('Words', 'size', [0, 1, 2, 3], ['small', 'medium', 'large', 'largest'], (b, v, i) => { b.textContent = 'a'; b.style.fontSize = [15, 19, 24, 30][i] + 'px'; b.style.lineHeight = '1'; });
      ch('Letters', 'letters', ['old', 'plain'], null, (b, v) => { b.textContent = v; b.style.fontFamily = v === 'plain' ? 'Plain, sans-serif' : 'Fell, serif'; });
      ch('Motion', 'motion', ['full', 'gentle']);
      ch('Touch', 'steady', ['quick', 'steady']);
      ch('Hand', 'hand', ['left', 'right']);
      ch('Sound', 'sound', ['off', 'quiet', 'full']);
      ch('Tick', 'tick', ['off', 'soft', 'full']);
      ch('Nights', 'nights', ['true', 'lighter']);
      page.appendChild(rows);
      const foot = el('div', 'foot');
      foot.appendChild(act('Forget this place', () => { seen = {}; save(); go('launch', {}); }, true));
      foot.appendChild(act('Back', () => go(from, {})));
      page.appendChild(foot);
      page.appendChild(el('p', 'credit', '© OpenStreetMap contributors · Fell Types by Igino Marini · Atkinson Hyperlegible'));
      note('PROTOTYPE · sound, tick and nights are kept but do nothing here');
    },
    leave() { smokeCv.style.display = 'none'; },
    frame() { sc.setTransform(1, 0, 0, 1, 0, 0); sc.fillStyle = '#060606'; sc.fillRect(0, 0, sceneCv.width, sceneCv.height); drawSmoke(0.06, 0); }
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
    const now = nowMs(), steady = set.steady === 'steady';
    oneZoom = now - lastTap < 320;      // touch twice, slide on the second: the one-handed way to draw back
    down = { x: p[0], y: p[1], t: now, moved: false, slack: steady ? 22 : 9 };
    holdTimer = setTimeout(() => { if (down && !down.moved && screens[cur].hold) { holding = true; screens[cur].hold(down.x, down.y); } }, steady ? 520 : 380);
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
    if (down && !down.moved && nowMs() - down.t < 380 && screens[cur].tap) { lastTap = nowMs(); screens[cur].tap(down.x, down.y); }
    down = null;
  };
  sceneCv.addEventListener('pointerup', up); sceneCv.addEventListener('pointercancel', up);
  sceneCv.addEventListener('wheel', (e) => { e.preventDefault(); if (screens[cur].pinch) screens[cur].pinch(e.deltaY > 0 ? 0.94 : 1.06); }, { passive: false });
  window.addEventListener('keydown', (e) => { if (e.key === 'Escape') closeLeaf(); });

  // ---------- the loop
  let last = nowMs();
  function frame(now) {
    if (STEP) now = stepMs;
    const dt = clamp((now - last) / 1000, 0, 0.1); last = now;
    const time = STILL ? 3.1 : (now - T0) / 1000;
    mk.setTransform(dpr, 0, 0, dpr, 0, 0); mk.clearRect(0, 0, W, Ht);
    smokeShown = false;
    const s = screens[cur];
    s.frame(now, dt, time);
    if (!smokeShown) smokeCv.style.display = 'none';
    smokePace(dt);
    if (leafOpen) { drawLeafShade(); drawRing(0.9); }
    drawSayShade(now, dt);
    window.__ready = true;
    if (!STEP) requestAnimationFrame(frame);
  }

  window.__tekton = { advance(ms) { stepMs += ms; frame(stepMs); }, get screen() { return cur; }, me, get loadT() { return loadT; }, get opening() { return opening; }, get adrift() { return adrift; }, get leafOpen() { return leafOpen; }, get set() { return set; }, get smoke() { return smoke ? 'webgl' : smokeErr; }, get attending() { return !!(screens[cur] && screens[cur].attend); } };   // for review scripts
  applySet();
  window.addEventListener('resize', resize);
  const first = Q.get('screen') || 'launch';
  (document.fonts && document.fonts.load ? Promise.all(['17px Fell', 'italic 17px Fell', '34px "Fell Large"', 'italic 22px "Fell Large"', '17px Plain'].map(f => document.fonts.load(f))) : Promise.resolve()).catch(() => 0).then(() => {
    resize(); go(screens[first] ? first : 'launch', {}); requestAnimationFrame(frame);
  });
})();
