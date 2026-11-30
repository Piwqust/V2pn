// The hub's timers: an error in one is logged and the hub goes on (lib/server.mjs every()).
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { loadConfig } from '../lib/config.mjs';
import { setQuiet } from '../lib/log.mjs';
import { createHub, every, startServer } from '../lib/server.mjs';
import { Client, startHub, tempDir, testNet } from './helpers.mjs';

test('the download counters failing to reach the database (busy, disk full) are logged, and the timer goes on', async () => {
  const env = await startHub();
  const lines = [];
  const write = process.stderr.write.bind(process.stderr);
  process.stderr.write = chunk => { lines.push(String(chunk)); return true; };
  setQuiet(false);
  let calls = 0;
  let timer;
  try {
    const { counter } = env.hub;
    counter.count('windows-x64');
    counter.db = { tx: () => { calls++; throw Object.assign(new Error('database is locked'), { code: 'ERR_SQLITE_ERROR' }); } };
    timer = every(5, 'download counters', () => counter.flush());
    for (let i = 0; i < 100 && calls < 2; i++) {
      counter.count('windows-x64');
      await new Promise(r => setTimeout(r, 10));
    }
  } finally {
    clearInterval(timer);
    process.stderr.write = write;
    setQuiet(true);
    await env.close();
  }
  assert.ok(calls >= 2, 'it ran again after the first failure');
  const errors = lines.filter(l => l.startsWith('{')).map(l => JSON.parse(l));
  assert.ok(errors.length >= 2);
  assert.deepEqual([errors[0].level, errors[0].msg, errors[0].error, errors[0].code], ['error', 'download counters failed', 'database is locked', 'ERR_SQLITE_ERROR']);
});

test('inherited download names are 404 and flushing cannot count them', async t => {
  const env = await startHub();
  t.after(() => env.close());
  const client = new Client(env.base);
  for (const name of ['toString', 'constructor']) assert.equal((await client.get(`/r/${name}`)).status, 404);
  env.hub.counter.flush();
  assert.deepEqual(env.hub.db.all('SELECT * FROM downloads'), []);
});

test('a busy database preserves all counts until a successful retry', async t => {
  const env = await startHub();
  t.after(() => env.close());
  const { counter, db } = env.hub;
  counter.count('windows-x64');
  counter.check('1.2.3');
  counter.failure({ to: '1.2.3', os: 'win', arch: 'x64', stage: 'download', code: 'http' });
  const busy = t.mock.method(db, 'tx', () => { throw Object.assign(new Error('busy'), { code: 'SQLITE_BUSY' }); });
  assert.throws(() => counter.flush(), { code: 'SQLITE_BUSY' });
  busy.mock.restore();
  for (const table of ['downloads', 'checks', 'update_failures']) assert.deepEqual(db.all(`SELECT count FROM ${table}`), []);
  counter.flush();
  counter.flush();
  for (const table of ['downloads', 'checks', 'update_failures']) assert.equal(db.get(`SELECT count FROM ${table}`).count, 1);
});

test('a root refresh that completes after server shutdown skips the closed database', async t => {
  const root = tempDir();
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const config = loadConfig({
    HUB_DATA: path.join(root, 'data'), HUB_PUBLIC_DIR: path.join(root, 'www'), HUB_ORIGIN: 'http://127.0.0.1', HUB_GEO_MIRROR: '0',
  });
  const hub = createHub({ ...config, port: 0 }, { net: testNet });
  const entered = Promise.withResolvers();
  const refreshed = Promise.withResolvers();
  const stopped = Promise.withResolvers();
  t.mock.method(process, 'exit', stopped.resolve);
  t.mock.method(hub.beta, 'refresh', async () => {});
  t.mock.method(hub.roots, 'refresh', signal => {
    entered.resolve(signal);
    return refreshed.promise;
  });
  const check = Promise.withResolvers();
  const refreshRoots = hub.refreshRoots.bind(hub);
  t.mock.method(hub, 'refreshRoots', signal => {
    const result = refreshRoots(signal);
    result.then(check.resolve, check.reject);
    return result;
  });
  const listening = startServer(hub);
  const stop = process.listeners('SIGTERM').at(-1);
  const interrupt = process.listeners('SIGINT').at(-1);
  try {
    await listening;
    const signal = await entered.promise;
    stop();
    assert.equal(await stopped.promise, 0);
    assert.equal(signal.aborted, true);
    assert.throws(() => hub.db.get('SELECT 1'), /not open/i);
    refreshed.resolve(true);
    assert.equal(await check.promise, false);
  } finally {
    stop();
    refreshed.resolve(false);
    await stopped.promise;
    process.off('SIGTERM', stop);
    process.off('SIGINT', interrupt);
  }
});
