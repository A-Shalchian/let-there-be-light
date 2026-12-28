const root = document.documentElement;
const day = document.querySelector('.day');
const hero = document.querySelector('.hero');
const percent = document.querySelector('.percent');
const path = document.querySelector('.path');
const ball = path.querySelector('.sun');
const dusk = document.querySelector('.dusk');
const setting = dusk.querySelector('.sun');
const night = dusk.querySelector('.night');
const theme = document.querySelector('meta[name="theme-color"]');
const still = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (v, lo = 0, hi = 1) => Math.min(hi, Math.max(lo, v));
const low = 15;
const rail = document.querySelector('.rail');
const knob = rail.querySelector('.knob');
const rays = [...rail.querySelectorAll('line')];

const ramps = {
  sky: [0x070a20, 0x12133a, 0x1b1b4f, 0x342c70, 0x4a3b8f, 0x4560b5, 0x5a9be6, 0x74b4f0, 0x8ccbfa],
  horizon: [0x141a45, 0x5a2f72, 0xf0785a, 0xffc98a, 0xe6f5ff],
  ground: [0x090d24, 0x171533, 0x241c41, 0x2a3b4b, 0x2f5753, 0x386a5a, 0x8fc28a, 0xaed5a5, 0xcfe8bd],
  hill: [0x10163a, 0x44305f, 0x4f7f7a, 0x5fa36e, 0x8ac592],
  sun: [0xff8b5e, 0xffa765, 0xffc36b, 0xffdfa8, 0xfffbe6],
  halo: [0xff7a4a, 0xff954f, 0xffb060, 0xffd292, 0xfff3c4],
};

const channels = (c) => [c >> 16, (c >> 8) & 255, c & 255];

function mix(stops, t) {
  const at = Math.min(t * (stops.length - 1), stops.length - 1.0001);
  const from = channels(stops[Math.floor(at)]);
  const to = channels(stops[Math.floor(at) + 1]);
  return from.map((c, i) => Math.round(c + (to[i] - c) * (at % 1)));
}

function luminance(rgb) {
  const [r, g, b] = rgb.map((c) => (c / 255 <= 0.04045 ? c / 3294.6 : ((c / 255 + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

const ink = (rgb) => (luminance(rgb) < 0.181 ? '#ffffff' : '#02030f');

let box = {};
let heroInk = '#ffffff';

function measure() {
  const wide = innerWidth >= 900;
  const spare = day.offsetHeight - hero.offsetHeight;
  box = {
    width: path.clientWidth,
    height: path.clientHeight,
    size: ball.offsetWidth,
    lift: wide ? hero.clientHeight * 0.34 : 0,
    run: spare > 10 ? spare : hero.offsetHeight * 0.6,
    page: Math.max(1, root.scrollHeight - innerHeight),
    rail: rail.clientHeight - knob.offsetHeight,
    railTop: rail.offsetTop + knob.offsetHeight / 2,
    duskTop: dusk.offsetTop,
    dusk: dusk.offsetHeight,
    duskBall: setting.offsetWidth,
    bands: [...document.querySelectorAll('[data-rail]')].map((e) => [e === hero ? 0 : e.getBoundingClientRect().top + scrollY, e.dataset.rail, getComputedStyle(e).backgroundColor]),
  };
}

function paint(value) {
  const t = value / 100;
  const p = clamp((value - low) / (100 - low));
  const set = (name, v) => hero.style.setProperty(name, v);
  const sky = mix(ramps.sky, t);
  const ground = mix(ramps.ground, t);
  heroInk = ink(sky);
  set('--sky', `rgb(${sky})`);
  set('--ground', `rgb(${ground})`);
  set('--horizon', `rgb(${mix(ramps.horizon, t)})`);
  set('--hill', `rgb(${mix(ramps.hill, t)})`);
  set('--sun', `rgb(${mix(ramps.sun, t)})`);
  set('--halo', mix(ramps.halo, t).join(' '));
  set('--sky-ink', heroInk);
  set('--ground-ink', ink(ground));
  set('--stars', Math.max(0, 0.8 - t * 2.2));
  set('--v', Math.round(value));
  const floor = box.height - box.size * 1.1 - (value < low ? (1 - value / low) * -box.size : 0);
  const top = floor - Math.sin((p * Math.PI) / 2) * (floor + box.lift);
  ball.style.transform = `translate3d(${p * (box.width - box.size)}px, ${top}px, 0)`;
  percent.textContent = `${Math.round(value)}%`;
}

let shown = 0;
let goal = low;
let place = 0;
let last = 0;
let frame = 0;

function drawRail(y) {
  const p = clamp(y / box.page);
  const at = p * box.rail;
  knob.style.transform = `translate3d(0, ${at}px, 0)`;
  rays.forEach((ray, i) => { ray.style.opacity = 0.3 + 0.7 * clamp(p * 8 - i); });
  const middle = y + box.railTop + at;
  const band = box.bands.findLast(([top]) => top <= middle) ?? box.bands[0];
  const above = box.bands.findLast(([top]) => top <= y + 1) ?? box.bands[0];
  theme.content = above[1] === 'hero' ? hero.style.getPropertyValue('--sky') : above[2];
  rail.style.setProperty('--ink', band[1] === 'hero' ? heroInk : band[1]);
}

function drawDusk(y) {
  const p = clamp((y + innerHeight - box.duskTop) / (innerHeight + box.dusk * 0.35));
  const from = box.dusk * 0.12;
  setting.style.transform = `translate3d(0, ${from + p * p * (box.dusk - from)}px, 0)`;
  night.style.opacity = clamp((p - 0.45) * 1.7);
}

function tick(now) {
  const dt = Math.min(50, now - last || 16);
  last = now;
  const ease = still.matches ? 1 : 1 - Math.exp(-dt / 80);
  shown += (goal - shown) * ease;
  place += (scrollY - place) * ease;
  if (Math.abs(goal - shown) < 0.05) shown = goal;
  if (Math.abs(scrollY - place) < 0.4) place = scrollY;
  paint(shown);
  drawDusk(place);
  drawRail(place);
  frame = shown === goal && place === scrollY ? 0 : requestAnimationFrame(tick);
  if (!frame) last = 0;
}

function wake() {
  if (!still.matches) goal = low + clamp(scrollY / box.run) * (100 - low);
  frame ||= requestAnimationFrame(tick);
}

root.classList.add('railed');
rail.hidden = false;
measure();
if (still.matches) goal = shown = 42;
place = scrollY;
wake();

addEventListener('scroll', wake, { passive: true });
new ResizeObserver(() => { measure(); wake(); }).observe(document.body);
addEventListener('resize', () => { measure(); wake(); });

let grip = null;
rail.addEventListener('pointerdown', (e) => {
  e.preventDefault();
  const at = clamp(scrollY / box.page) * box.rail;
  const y = e.clientY - rail.getBoundingClientRect().top;
  grip = knob.contains(e.target) ? y - at : knob.offsetHeight / 2;
  rail.setPointerCapture(e.pointerId);
  drag(e);
});
function drag(e) {
  if (grip === null) return;
  const y = e.clientY - rail.getBoundingClientRect().top - grip;
  scrollTo({ top: clamp(y / box.rail) * box.page, behavior: 'instant' });
}
rail.addEventListener('pointermove', drag);
for (const type of ['pointerup', 'pointercancel']) rail.addEventListener(type, () => { grip = null; });

const systems = document.querySelector('.systems');
new IntersectionObserver(([entry], observer) => {
  if (!entry.isIntersecting) return;
  systems.classList.add('seen');
  observer.disconnect();
}, { threshold: 0.6 }).observe(systems);

const shot = document.querySelector('#shot');
const switcher = document.querySelector('.switcher');
const themes = [...switcher.elements.theme];
const file = (name, look) => `media/${name.toLowerCase()}-${look}.webp`;
let turn = 0;

async function show() {
  const look = switcher.elements.look.value;
  const pick = themes.find((t) => t.checked);
  const mine = ++turn;
  const next = new Image();
  next.src = file(pick.value, look);
  await next.decode().catch(() => {});
  if (mine !== turn) return;
  if (!still.matches) await shot.animate({ opacity: 0, transform: 'scale(0.97)' }, { duration: 110, easing: 'ease-in' }).finished;
  if (mine !== turn) return;
  shot.alt = `${pick.value} theme, ${look}: ${pick.dataset.alt}`;
  shot.src = next.src;
  shot.width = next.naturalWidth / 2;
  shot.height = next.naturalHeight / 2;
  shot.style.setProperty('--w', next.naturalWidth / 2);
  if (!still.matches) shot.animate({ opacity: [0, 1], transform: ['scale(0.97)', 'none'] }, { duration: 240, easing: 'cubic-bezier(0.2, 0.7, 0.2, 1)' });
}
switcher.addEventListener('change', show);

new IntersectionObserver((entries, observer) => {
  if (!entries.some((e) => e.isIntersecting)) return;
  observer.disconnect();
  for (const t of themes) for (const look of ['dark', 'light']) new Image().src = file(t.value, look);
}).observe(switcher);

const demo = document.querySelector('#demo');
const play = document.querySelector('#play');
let wanted = !still.matches;

demo.addEventListener('play', () => { play.textContent = 'Pause demo'; });
demo.addEventListener('pause', () => { play.textContent = 'Play demo'; });
play.hidden = false;
play.addEventListener('click', () => {
  wanted = demo.paused;
  if (wanted) demo.play();
  else demo.pause();
});
still.addEventListener('change', () => location.reload());

new IntersectionObserver(([entry]) => {
  if (!entry.isIntersecting) demo.pause();
  else if (wanted) demo.play().catch(() => {});
}).observe(demo);
