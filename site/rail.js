(() => {
  const root = document.documentElement;
  const theme = document.querySelector('meta[name="theme-color"]');
  const still = matchMedia('(prefers-reduced-motion: reduce)');
  const clamp = (v) => Math.min(1, Math.max(0, v));

  const rail = document.createElement('div');
  rail.className = 'rail';
  rail.setAttribute('aria-hidden', 'true');
  const rays = Array.from({ length: 8 }, (_, i) => `<line x1="12" y1="3.1" x2="12" y2="1.7" transform="rotate(${i * 45} 12 12)"/>`).join('');
  rail.innerHTML = `<div class="knob"><svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="4.8"/>${rays}</svg></div>`;
  document.body.append(rail);
  const knob = rail.firstChild;
  const lines = [...rail.querySelectorAll('line')];

  let box;
  let place = scrollY;
  let last = 0;
  let frame = 0;

  function measure() {
    const page = root.scrollHeight - innerHeight;
    rail.hidden = page < 10;
    root.classList.toggle('railed', !rail.hidden);
    box = {
      page: Math.max(1, page),
      rail: rail.clientHeight - knob.offsetHeight,
      top: rail.offsetTop + knob.offsetHeight / 2,
      bands: [...document.querySelectorAll('[data-rail], .screen')].flatMap((node) => {
        const { top, height, right } = node.getBoundingClientRect();
        const from = node.classList.contains('hero') ? 0 : top + scrollY;
        return right > innerWidth - rail.offsetWidth / 2 ? [{ node, from, to: from + height }] : [];
      }),
    };
  }

  function draw() {
    const p = clamp(place / box.page);
    const at = p * box.rail;
    knob.style.transform = `translate3d(0, ${at}px, 0)`;
    lines.forEach((line, i) => { line.style.opacity = 0.3 + 0.7 * clamp(p * 8 - i); });
    const middle = place + box.top + at;
    const band = box.bands.findLast((b) => b.from <= middle && middle < b.to)
      ?? box.bands.findLast((b) => 'rail' in b.node.dataset && b.from <= middle);
    rail.style.color = getComputedStyle(band?.node ?? document.body).color;
    const above = box.bands.findLast((b) => 'rail' in b.node.dataset && b.from <= place + 1);
    const shade = above && getComputedStyle(above.node).backgroundColor;
    if (shade && shade !== 'rgba(0, 0, 0, 0)') theme.content = shade;
  }

  function tick(now) {
    const dt = Math.min(50, now - last || 16);
    last = now;
    place += (scrollY - place) * (still.matches ? 1 : 1 - Math.exp(-dt / 80));
    if (Math.abs(scrollY - place) < 0.4) place = scrollY;
    draw();
    frame = place === scrollY ? 0 : requestAnimationFrame(tick);
    if (!frame) last = 0;
  }

  const wake = () => { frame ||= requestAnimationFrame(tick); };
  const settle = () => { measure(); wake(); };

  settle();
  addEventListener('scroll', wake, { passive: true });
  addEventListener('resize', settle);
  new ResizeObserver(settle).observe(document.body);
  document.addEventListener('change', () => { for (const wait of [150, 300, 550]) setTimeout(wake, wait); });

  let grip = null;
  function drag(e) {
    if (grip === null) return;
    const y = e.clientY - rail.getBoundingClientRect().top - grip;
    scrollTo({ top: clamp(y / box.rail) * box.page, behavior: 'instant' });
  }
  rail.addEventListener('pointerdown', (e) => {
    if (e.button) return;
    e.preventDefault();
    const y = e.clientY - rail.getBoundingClientRect().top;
    grip = knob.contains(e.target) ? y - clamp(scrollY / box.page) * box.rail : knob.offsetHeight / 2;
    rail.setPointerCapture(e.pointerId);
    drag(e);
  });
  rail.addEventListener('pointermove', drag);
  for (const type of ['pointerup', 'pointercancel']) rail.addEventListener(type, () => { grip = null; });
})();
