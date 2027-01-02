const ticks = [...document.querySelectorAll('.tick input')];
const rays = document.querySelectorAll('.progress .ray');
const count = document.querySelector('.count');
const reset = document.querySelector('#reset');

function show() {
  const done = ticks.filter((t) => t.checked).length;
  ticks.forEach((t, i) => rays[i].classList.toggle('lit', t.checked));
  count.textContent = done === ticks.length ? 'All 8 steps done' : `${done} of 8 steps done`;
  reset.hidden = done === 0;
}

function save() {
  try {
    sessionStorage.setItem('steps', ticks.map((t) => Number(t.checked)).join(''));
  } catch {}
  show();
}

try {
  const saved = sessionStorage.getItem('steps') ?? '';
  ticks.forEach((t, i) => { t.checked = saved[i] === '1'; });
} catch {}
show();

for (const t of ticks) t.addEventListener('change', save);
reset.addEventListener('click', () => {
  for (const t of ticks) t.checked = false;
  save();
  ticks[0].focus();
});

const send = document.querySelector('#send');
const link = 'https://light.itsarash.dev/install';
send.hidden = !navigator.share && !navigator.clipboard;
send.textContent = navigator.share ? 'Send the link to your PC' : 'Copy the link';
send.addEventListener('click', async () => {
  try {
    if (navigator.share) {
      await navigator.share({ title: 'Install Let There Be Light', url: link });
    } else {
      await navigator.clipboard.writeText(link);
      send.textContent = 'Link copied';
    }
  } catch (e) {
    if (e.name !== 'AbortError') send.textContent = 'Could not share. Type the address on your PC';
  }
});

const picker = document.querySelector('#file');
const result = document.querySelector('#result');
const expected = document.querySelector('#hash').textContent.trim();
document.querySelector('#checker').hidden = !crypto.subtle;
picker.addEventListener('change', async () => {
  const [file] = picker.files;
  if (!file) return;
  result.textContent = 'Checking.';
  try {
    const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', await file.arrayBuffer()));
    const code = [...digest].map((b) => b.toString(16).padStart(2, '0')).join('');
    result.textContent = code === expected
      ? 'It matches. This is the 1.1.1 installer from this site.'
      : `${file.name} does not match. Do not open it. Download the installer again and check the new file.`;
  } catch {
    result.textContent = 'The browser could not read that file. Try the PowerShell command below.';
  }
  picker.value = '';
});

const open = () => {
  const target = location.hash && document.getElementById(location.hash.slice(1));
  if (target instanceof HTMLDetailsElement) target.open = true;
};
addEventListener('hashchange', open);
document.addEventListener('click', (e) => {
  if (e.target.closest?.('a[href^="#"]')?.hash === location.hash) open();
});
open();
