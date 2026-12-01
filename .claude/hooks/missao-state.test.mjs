import { test, beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, writeFileSync, symlinkSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';
import {
  DURACAO_MS, arquivoEstado, ler, ativar, desativar, renovar,
  registrarPR, aprovarSha, limitePesados,
} from './missao-state.mjs';

const script = join(dirname(fileURLToPath(import.meta.url)), 'missao-state.mjs');
let pasta;

beforeEach(() => {
  pasta = mkdtempSync(join(tmpdir(), 'missao-'));
  process.env.MISSAO_STATE_FILE = join(pasta, 'sub', 'missao.json');
});

test('ativar cria missão com issue, prs vazio, shaAprovado null e expiraEm = ativadaEm + 2 h', () => {
  const agora = new Date('2026-11-30T10:00:00Z');
  const m = ativar({ issue: 7, agora });
  assert.equal(m.issue, 7);
  assert.deepEqual(m.prs, []);
  assert.equal(m.shaAprovado, null);
  assert.equal(m.ativadaEm, agora.toISOString());
  assert.equal(new Date(m.expiraEm).getTime(), agora.getTime() + DURACAO_MS);
  assert.deepEqual(ler(agora), m);
});

test('ativar com missão ativa lança erro', () => {
  ativar({ issue: 1, agora: new Date() });
  assert.throws(() => ativar({ issue: 2, agora: new Date() }));
});

test('ativar com issue 0, -1 ou "abc" lança erro', () => {
  for (const issue of [0, -1, 'abc']) {
    assert.throws(() => ativar({ issue, agora: new Date() }));
  }
});

test('ler devolve null sem arquivo e null depois de expiraEm', () => {
  const agora = new Date('2026-11-30T10:00:00Z');
  assert.equal(ler(agora), null);
  ativar({ issue: 3, agora });
  assert.notEqual(ler(agora), null);
  assert.equal(ler(new Date(agora.getTime() + DURACAO_MS + 1)), null);
});

test('ler lança erro com JSON inválido no arquivo', () => {
  ativar({ issue: 3, agora: new Date() });
  writeFileSync(arquivoEstado(), '{quebrado');
  assert.throws(() => ler());
});

test('renovar empurra expiraEm', () => {
  const agora = new Date();
  ativar({ issue: 4, agora });
  const depois = new Date(agora.getTime() + 60 * 60 * 1000);
  const m = renovar({ agora: depois });
  assert.equal(new Date(m.expiraEm).getTime(), depois.getTime() + DURACAO_MS);
});

test('renovar sem missão lança erro', () => {
  assert.throws(() => renovar({ agora: new Date() }));
});

test('registrarPR aceita develop, recusa main e não duplica', () => {
  ativar({ issue: 5, agora: new Date() });
  registrarPR({ numero: 10, base: 'develop' });
  const m = registrarPR({ numero: 10, base: 'develop' });
  assert.deepEqual(m.prs, [{ numero: 10, base: 'develop' }]);
  assert.throws(() => registrarPR({ numero: 11, base: 'main' }));
});

test('aprovarSha aceita 40 hex minúsculos e recusa "abc" e 40 hex maiúsculos', () => {
  ativar({ issue: 6, agora: new Date() });
  const sha = 'a'.repeat(40);
  assert.equal(aprovarSha({ sha }).shaAprovado, sha);
  assert.throws(() => aprovarSha({ sha: 'abc' }));
  assert.throws(() => aprovarSha({ sha: 'A'.repeat(40) }));
});

test('limitePesados', () => {
  assert.equal(limitePesados(8 * 1024 ** 3), 1);
  assert.equal(limitePesados(24 * 1024 ** 3), 2);
});

test('desativar apaga o arquivo e não falha sem ele', () => {
  desativar();
  ativar({ issue: 8, agora: new Date() });
  desativar();
  assert.equal(ler(), null);
});

test('CLI status sem missão imprime {"missao":null,"limitePesados":N}', () => {
  const r = spawnSync(process.execPath, [script, 'status'], { encoding: 'utf8', env: process.env });
  assert.equal(r.status, 0);
  const saida = JSON.parse(r.stdout);
  assert.equal(saida.missao, null);
  assert.ok([1, 2].includes(saida.limitePesados));
});

test('CLI ativar e status', () => {
  const a = spawnSync(process.execPath, [script, 'ativar', '9'], { encoding: 'utf8', env: process.env });
  assert.equal(a.status, 0);
  const s = spawnSync(process.execPath, [script, 'status'], { encoding: 'utf8', env: process.env });
  assert.equal(JSON.parse(s.stdout).missao.issue, 9);
});

test('CLI subcomando desconhecido sai com código 1 e stderr começando com "ERRO "', () => {
  const r = spawnSync(process.execPath, [script, 'xyz'], { encoding: 'utf8', env: process.env });
  assert.equal(r.status, 1);
  assert.ok(r.stderr.startsWith('ERRO '));
});

test('CLI funciona chamada por symlink para o script', (t) => {
  if (process.platform === 'win32') return t.skip('symlink exige privilégio no Windows');
  const link = join(pasta, 'link.mjs');
  symlinkSync(script, link);
  const a = spawnSync(process.execPath, [link, 'ativar', '12'], { encoding: 'utf8', env: process.env });
  assert.equal(a.status, 0);
  assert.equal(ler().issue, 12);
});
