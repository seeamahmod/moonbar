// Extracts the Nucleo icons Moonbar uses into assets/icons.txt (name <TAB> svg body).
import fs from 'fs'; import os from 'os';
const names = `gear magnifier volume-up volume-xmark wifi battery-full music media-play media-pause media-next
media-previous circle-minus calendar chevron-left chevron-right moon sun power-off bell grid-2 trash pin xmark check lock palette monitor
arrow-down arrow-up sliders cloud cloud-showers cloud-snow cloud-bolt cloud-fog sun-cloud moon-cloud folder refresh image window
microchip hard-drive stopwatch target camera accessibility color-palette-2 brightness-increase contrast paintbrush speaker sleeping-time list-checkbox inbox copy circle-info globe grid-layout gauge bolt
sidebar-right-3 droplet wind location plus minus door-open house download clock layers eye-slash chevron-up wifi-off keyboard shield arrow-rotate-anticlockwise`.split(/\s+/);
const all = Object.values(JSON.parse(fs.readFileSync(os.homedir() + '/.nucleo/skills/ui/icons.json')).icons)
  .filter(i => i.fills.includes('outline') && i.sizes.includes('18px'));
const out = [];
for (const n of names) {
  const i = all.find(x => x.label === n);
  if (!i) { console.log('missing', n, all.filter(x => n.split('-').every(p => x.label.includes(p))).map(x => x.label).join(' ')); continue; }
  out.push(n + '\t' + i.svg.replace(/var\(--nucleo-stroke-width, ([\d.]+)\)/g, '$1').replace(/\s+/g, ' '));
}
// The wired-network picture only exists in the 24px Sharp family: scale it to 18 and drop its stacked faint copies.
const sharp = Object.values(JSON.parse(fs.readFileSync(os.homedir() + '/.nucleo/skills/sharp/icons.json')).icons).find(i => i.label === 'monitor-plug' && i.fills.includes('outline'));
out.push('monitor-plug\t' + sharp.svg.match(/<path[^>]*><\/path>/g).filter(p => !p.includes('stroke-opacity')).join(' ').replace(/stroke-width="2"/g, 'stroke-width="1.5"').replace(/<path /g, '<path transform="matrix(.75 0 0 .75 0 0)" '));
fs.writeFileSync(new URL('../assets/icons.txt', import.meta.url), out.join('\n'));
console.log(out.length, 'icons', [...new Set(out.join('').match(/<[a-z]+/g))].join(' '));
