// The draft on its way to the hub: one request at a time, the newest state wins, and nothing that was typed while a
// request was under way is lost or sent with a revision the hub no longer has.
export class Saver {
  #timer = 0;

  /** There is something the hub does not have yet. */
  dirty = false;

  /** Saving has stopped until the person decides (the tab was changed elsewhere, the session ended). */
  stuck = false;

  /** Settles when the request under way is over; null when there is none. */
  busy = null;

  /**
   * <send>() puts what is on the page now; <failed>(error) says whether to stop (true) or to try again in <retry> ms.
   * A change goes out <delay> ms after the last one.
   */
  constructor({ send, failed, delay = 700, retry = 5000 }) {
    Object.assign(this, { send, failed, delay, retry });
  }

  /** Something changed. */
  later() {
    this.dirty = true;
    this.#after(this.delay);
  }

  /** Resolves to whether everything is on the hub. */
  async now() {
    clearTimeout(this.#timer);
    while (this.busy) await this.busy;
    if (!this.dirty || this.stuck) return !this.dirty;
    return this.#hold(this.#put());
  }

  /**
   * <work>() is a request that moves the tab's revision by itself (publishing, going back). It waits for the one under
   * way, and changes made meanwhile wait for it: they are sent afterwards, with the revision it brought.
   */
  async alone(work) {
    while (this.busy) await this.busy;
    return this.#hold(work());
  }

  /** What is on the page is the hub's own again: there is nothing to send. */
  clean() {
    clearTimeout(this.#timer);
    this.dirty = false;
  }

  #after(ms) {
    clearTimeout(this.#timer);
    this.#timer = setTimeout(() => void this.now(), ms);
  }

  async #put() {
    this.dirty = false;
    try {
      await this.send();
      return true;
    } catch (e) {
      this.dirty = true;
      if (this.failed(e)) this.stuck = true;
      else this.#after(this.retry);
      return false;
    }
  }

  #hold(run) {
    const held = run.then(() => {}, () => {}).finally(() => { if (this.busy === held) this.busy = null; });
    this.busy = held;
    return run;
  }
}
