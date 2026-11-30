// Astro adapter (ClientRouter). Call start(setup) once from the layout's <script>.
// The leave animation runs IN PARALLEL with fetching the next page, so transitions add no latency.
import { boot, cancelLeave, cleanup, enter, leave, syncFlags } from './index';

let direction: 'forward' | 'back' = 'forward';
/** Which way the last navigation went: the glass pane slides left to right forward, right to left back. */
export const navDirection = () => direction;

export function start(setup?: () => void) {
  let preparing: AbortSignal | null = null;
  let swapped = false;
  document.addEventListener('astro:before-preparation', (e) => {
    const load = e.loader;
    e.loader = async () => {
      if (e.signal.aborted) return;
      preparing = e.signal;
      direction = e.direction === 'back' ? 'back' : 'forward';
      const cancel = () => {
        if (preparing !== e.signal) return;
        preparing = null;
        cancelLeave();
      };
      e.signal.addEventListener('abort', cancel, { once: true });
      try {
        await Promise.all([leave(), load().then(() => {
          // Astro prevents preparation when the fetch fails and falls back to a full navigation.
          if (e.defaultPrevented) cancel();
        })]);
      } catch (error) {
        e.preventDefault();
        cancel();
        console.error(error);
      }
    };
  });
  document.addEventListener('astro:before-swap', (e) => {
    if (preparing === e.signal) preparing = null;
    swapped = true;
    cleanup();
  });
  document.addEventListener('astro:after-swap', () => syncFlags());
  document.addEventListener('astro:page-load', () => {
    if (!swapped) return;
    swapped = false;
    void enter({ transition: !preparing });
  });
  // Module scripts run after parsing: boot now instead of waiting for the first astro:page-load.
  boot(setup);
}
