const root = document.documentElement;
const light = document.querySelector('#light');
const percent = document.querySelector('.percent');
const theme = document.querySelector('meta[name="theme-color"]');

const ramps = {
  sky: [0x070a20, 0x12133a, 0x1b1b4f, 0x342c70, 0x4a3b8f, 0x4560b5, 0x5a9be6, 0x74b4f0, 0x8ccbfa],
  horizon: [0x141a45, 0x5a2f72, 0xf0785a, 0xffc98a, 0xe6f5ff],
  ground: [0x090d24, 0x171533, 0x241c41, 0x2a3b4b, 0x2f5753, 0x386a5a, 0x8fc28a, 0xaed5a5, 0xcbe7be],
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

const ink = (rgb) => (luminance(rgb) < 0.181 ? '#fff' : '#02030f');

function paint(value) {
  const t = value / 100;
  const set = (name, v) => root.style.setProperty(name, v);
  const sky = mix(ramps.sky, t);
  const ground = mix(ramps.ground, t);
  set('--sky', `rgb(${sky})`);
  set('--ground', `rgb(${ground})`);
  set('--horizon', `rgb(${mix(ramps.horizon, t)})`);
  set('--hill', `rgb(${mix(ramps.hill, t)})`);
  set('--sun', `rgb(${mix(ramps.sun, t)})`);
  set('--halo', mix(ramps.halo, t).join(' '));
  set('--sky-ink', ink(sky));
  set('--ground-ink', ink(ground));
  set('--stars', Math.max(0, 0.8 - t * 2.2));
  set('--v', value);
  set('--rise', Math.sin((t * Math.PI) / 2));
  theme.content = `rgb(${sky})`;
  percent.textContent = `${Math.round(value)}%`;
  light.setAttribute('aria-valuetext', `${Math.round(value)} percent`);
}

const still = matchMedia('(prefers-reduced-motion: reduce)');
const start = 42;
let sunrise = 0;

light.addEventListener('input', () => {
  cancelAnimationFrame(sunrise);
  paint(light.valueAsNumber);
});
for (const type of ['pointerdown', 'keydown']) {
  light.addEventListener(type, () => cancelAnimationFrame(sunrise));
}

if (still.matches) {
  light.value = start;
  paint(start);
} else {
  let began;
  const step = (now) => {
    began ??= now;
    const p = Math.min((now - began) / 1800, 1);
    const value = start * (1 - (1 - p) ** 3);
    light.value = value;
    paint(value);
    if (p < 1) sunrise = requestAnimationFrame(step);
  };
  light.value = 0;
  paint(0);
  sunrise = requestAnimationFrame(step);
}

const shot = document.querySelector('#shot');
const switcher = document.querySelector('.switcher form');
const themes = [...switcher.elements.theme];
const file = (theme, look) => `media/${theme.toLowerCase()}-${look}.webp`;

function show() {
  const look = switcher.elements.look.value;
  const theme = themes.find((t) => t.checked);
  shot.alt = `${theme.value} theme, ${look}: ${theme.dataset.alt}`;
  shot.src = file(theme.value, look);
}

shot.addEventListener('load', () => {
  const width = shot.naturalWidth / 2;
  shot.width = width;
  shot.height = shot.naturalHeight / 2;
  shot.style.setProperty('--w', width);
});
switcher.addEventListener('change', show);

new IntersectionObserver((entries, observer) => {
  if (!entries.some((e) => e.isIntersecting)) return;
  observer.disconnect();
  show();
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
still.addEventListener('change', () => {
  wanted = !still.matches;
  if (still.matches) demo.pause();
});

new IntersectionObserver(([entry]) => {
  if (!entry.isIntersecting) demo.pause();
  else if (wanted) demo.play().catch(() => {});
}).observe(demo);
