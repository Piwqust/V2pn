// Astro adapter (ClientRouter). Call start(setup) once from the layout's <script>.
// The page change itself is the browser's view transition (styles/transition.css): the engine only tears the old page
// down before the swap and brings the new one up after it, so the new page's own motion plays while the glass opens.
import { boot, cleanup, enter, syncFlags } from './index';

export function start(setup?: () => void) {
  let swapped = false;
  document.addEventListener('astro:before-swap', () => {
    swapped = true;
    cleanup();
  });
  document.addEventListener('astro:after-swap', () => syncFlags());
  document.addEventListener('astro:page-load', () => {
    if (!swapped) return;
    swapped = false;
    enter();
  });
  // Module scripts run after parsing: boot now instead of waiting for the first astro:page-load.
  boot(setup);
}
