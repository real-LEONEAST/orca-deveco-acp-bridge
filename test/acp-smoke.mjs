#!/usr/bin/env node
// End-to-end ACP smoke test. Requires a real, signed-in DevEco Code install.
// Usage: node test/acp-smoke.mjs [path-to-orca-deveco-or-deveco]

import { spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
import { delimiter, isAbsolute, resolve } from 'node:path';
import process from 'node:process';

const positional = process.argv[2];
const wrapper = positional ? resolve(positional) : defaultWrapper();
if (!existsSync(wrapper)) {
  fail(`wrapper not found: ${wrapper}`);
}

const child = spawn(wrapper, ['acp'], {
  stdio: ['pipe', 'pipe', 'pipe'],
  windowsHide: true,
});

let nextId = 1;
const pending = new Map();
let stderr = '';
let buffer = '';
const updates = [];

child.stderr.setEncoding('utf8');
child.stderr.on('data', (chunk) => {
  stderr += chunk;
  if (process.env.DEVECO_ACP_VERBOSE) process.stderr.write(chunk);
});

child.stdout.setEncoding('utf8');
child.stdout.on('data', (chunk) => {
  buffer += chunk;
  for (;;) {
    const newline = buffer.indexOf('\n');
    if (newline < 0) break;
    const line = buffer.slice(0, newline).trim();
    buffer = buffer.slice(newline + 1);
    if (!line) continue;
    let message;
    try {
      message = JSON.parse(line);
    } catch {
      if (process.env.DEVECO_ACP_VERBOSE) console.error('non-JSON:', line);
      continue;
    }
    if (message.method === 'session/update') {
      updates.push(message.params);
      continue;
    }
    if (message.method === 'session/request_permission') {
      // This smoke test only sends a read-only prompt, but answer explicitly
      // if a future DevEco build asks for permission anyway.
      send({
        jsonrpc: '2.0',
        id: message.id,
        result: { outcome: { outcome: 'selected', optionId: 'allow-once' } },
      });
      continue;
    }
    if (message.id !== undefined && pending.has(message.id)) {
      const { resolve: ok, reject } = pending.get(message.id);
      pending.delete(message.id);
      if (message.error) reject(new Error(JSON.stringify(message.error)));
      else ok(message.result);
    }
  }
});

child.on('error', (error) => fail(`failed to start wrapper: ${error.message}`));
child.on('exit', (code, signal) => {
  for (const { reject } of pending.values()) {
    reject(new Error(`ACP process exited early (code=${code}, signal=${signal})`));
  }
  pending.clear();
});

try {
  const init = await request('initialize', {
    protocolVersion: 1,
    clientCapabilities: {
      fs: { readTextFile: true, writeTextFile: true },
      terminal: false,
    },
    clientInfo: { name: 'orca-deveco-acp-bridge-smoke', version: '0.1.0' },
  });
  if (init.protocolVersion !== 1) {
    throw new Error(`unexpected ACP protocol version: ${JSON.stringify(init.protocolVersion)}`);
  }
  console.log(`PASS initialize: protocolVersion=${init.protocolVersion}, agent=${init.agentInfo?.name ?? 'unknown'} ${init.agentInfo?.version ?? ''}`.trim());

  const session = await request('session/new', {
    cwd: process.cwd(),
    mcpServers: [],
  });
  if (!session.sessionId) throw new Error('session/new did not return sessionId');
  const models = (session.configOptions ?? []).find((option) => option.category === 'model');
  console.log(`PASS session/new: sessionId=${session.sessionId}, models=${models?.options?.length ?? 0}`);

  const prompt = process.env.DEVECO_ACP_PROMPT ?? '只回复两个字：OK';
  const result = await request('session/prompt', {
    sessionId: session.sessionId,
    prompt: [{ type: 'text', text: prompt }],
  }, 180_000);
  if (!result.stopReason) throw new Error(`session/prompt returned no stopReason: ${JSON.stringify(result)}`);
  console.log(`PASS session/prompt: stopReason=${result.stopReason}, updates=${updates.length}`);
  console.log('Smoke test passed.');
} catch (error) {
  fail(`${error.message}${stderr ? `\n--- DevEco stderr ---\n${stderr.slice(-4000)}` : ''}`);
} finally {
  if (!child.killed) child.kill();
}

function defaultWrapper() {
  if (process.env.ORCA_DEVECO_WRAPPER) return resolve(process.env.ORCA_DEVECO_WRAPPER);
  const local = process.platform === 'win32' ? resolve('dist', 'orca-deveco.exe') : resolve('bin', 'orca-deveco');
  if (existsSync(local)) return local;
  if (process.platform !== 'win32') {
    const found = which('orca-deveco');
    if (found) return found;
  }
  return local;
}

function which(name) {
  for (const directory of (process.env.PATH ?? '').split(delimiter)) {
    if (!directory) continue;
    const candidate = resolve(directory, name);
    if (existsSync(candidate)) return candidate;
  }
  return null;
}

function send(message) {
  child.stdin.write(`${JSON.stringify(message)}\n`);
}

function request(method, params, timeoutMs = 60_000) {
  const id = nextId++;
  return new Promise((ok, reject) => {
    const timer = setTimeout(() => {
      pending.delete(id);
      reject(new Error(`timeout waiting for ${method} (${timeoutMs} ms)`));
    }, timeoutMs);
    pending.set(id, {
      resolve: (value) => { clearTimeout(timer); ok(value); },
      reject: (error) => { clearTimeout(timer); reject(error); },
    });
    send({ jsonrpc: '2.0', id, method, params });
  });
}

function fail(message) {
  console.error(`FAIL: ${message}`);
  process.exit(1);
}

