import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  LIBERA,
  bloqueio,
  normalizarCaminho,
  dentro,
  ehSegredo,
  ehProtegido,
  decidir,
} from './esteira-guard.mjs';

const script = join(dirname(fileURLToPath(import.meta.url)), 'esteira-guard.mjs');
const FRASE = 'Barreira da missão: não contorne nem desative; devolva `RESULTADO: bloqueado` citando esta mensagem.';

const missao = {
  issue: 3,
  ativadaEm: '2026-11-30T10:00:00.000Z',
  expiraEm: '2099-01-01T00:00:00.000Z',
  prs: [],
  shaAprovado: null,
};

// Cada caso roda com a raiz POSIX e com a raiz do Windows.
const raizes = [
  { nome: 'posix', raiz: '/r/valdren', sep: '/' },
  { nome: 'windows', raiz: 'C:\\r\\valdren', sep: '\\' },
];

function evento(ferramenta, entrada, raiz) {
  return { tool_name: ferramenta, tool_input: entrada, cwd: raiz };
}

function caminho(raiz, sep, relativo) {
  return `${raiz}${sep}${relativo.split('/').join(sep)}`;
}

for (const { nome, raiz, sep } of raizes) {
  const c = (rel) => caminho(raiz, sep, rel);
  const dec = (ferramenta, entrada, m = missao) => decidir(evento(ferramenta, entrada, raiz), m, { raiz });

  test(`[${nome}] sem missão libera Write em .claude/hooks/x.mjs`, () => {
    assert.deepEqual(dec('Write', { file_path: c('.claude/hooks/x.mjs') }, null), LIBERA);
    assert.deepEqual(dec('Read', { file_path: c('.env') }, null), LIBERA);
  });

  test(`[${nome}] Read de segredos bloqueia; src/env.cs libera`, () => {
    for (const rel of ['.env', 'config/.env.local', 'a/b.pem', 'credenciais/x']) {
      assert.equal(dec('Read', { file_path: c(rel) }).bloquear, true, rel);
    }
    assert.equal(dec('Read', { file_path: c('src/env.cs') }).bloquear, false);
  });

  test(`[${nome}] Grep e Glob com segredo bloqueiam`, () => {
    assert.equal(dec('Grep', { pattern: 'x', path: c('secrets/a') }).bloquear, true);
    assert.equal(dec('Glob', { pattern: '**/*.pem' }).bloquear, true);
    assert.equal(dec('Glob', { pattern: '**/*.cs', path: c('src') }).bloquear, false);
    assert.equal(dec('Grep', { pattern: 'x', glob: '.env*' }).bloquear, true);
  });

  test(`[${nome}] Write em .claude/ bloqueia; em .claude/state/ libera`, () => {
    assert.equal(dec('Write', { file_path: c('.claude/hooks/x.mjs') }).bloquear, true);
    assert.equal(dec('Write', { file_path: c('.claude/state/planos/issue-3.md') }).bloquear, false);
    assert.equal(dec('Edit', { file_path: c('.claude/agents/a.md') }).bloquear, true);
    assert.equal(dec('MultiEdit', { file_path: c('.claude/agents/a.md') }).bloquear, true);
    assert.equal(dec('NotebookEdit', { notebook_path: c('.claude/n.ipynb') }).bloquear, true);
  });

  test(`[${nome}] Write em worktree com .claude/ bloqueia`, () => {
    assert.equal(dec('Write', { file_path: c('.worktrees/feature-3-x/.claude/agents/a.md') }).bloquear, true);
  });

  test(`[${nome}] Write em .github/workflows bloqueia; ISSUE_TEMPLATE libera`, () => {
    assert.equal(dec('Write', { file_path: c('.github/workflows/ci.yml') }).bloquear, true);
    assert.equal(dec('Write', { file_path: c('.github/ISSUE_TEMPLATE/bug.yml') }).bloquear, false);
  });

  test(`[${nome}] Write fora da raiz bloqueia; dentro libera`, () => {
    assert.equal(dec('Write', { file_path: '/tmp/x' }).bloquear, true);
    assert.equal(dec('Write', { file_path: c('src/a.cs') }).bloquear, false);
    assert.equal(dec('Write', { file_path: c('../outro/a.cs') }).bloquear, true);
  });

  test(`[${nome}] Write em segredo bloqueia`, () => {
    assert.equal(dec('Write', { file_path: c('src/.env') }).bloquear, true);
  });

  test(`[${nome}] caminho relativo é resolvido contra o cwd`, () => {
    assert.equal(dec('Write', { file_path: '.claude/hooks/x.mjs' }).bloquear, true);
    assert.equal(dec('Write', { file_path: 'src/a.cs' }).bloquear, false);
  });

  test(`[${nome}] Bash, MCP github e ferramentas não tratadas liberam`, () => {
    assert.deepEqual(dec('Bash', { command: 'ls' }), LIBERA);
    assert.deepEqual(dec('mcp__github__get_me', {}), LIBERA);
    assert.deepEqual(dec('WebSearch', { query: 'x' }), LIBERA);
  });
}

test('Windows: formas C:\\, c:/ e /c/ são protegidas, sem diferenciar maiúsculas na unidade', () => {
  const ctx = { raiz: 'C:\\r\\valdren' };
  for (const p of ['C:\\r\\valdren\\.claude\\hooks\\x.mjs', 'c:/r/valdren/.claude/x', '/c/r/valdren/.claude/x', 'C:/r/valdren/.CLAUDE/x']) {
    const r = decidir(evento('Write', { file_path: p }, ctx.raiz), missao, ctx);
    assert.equal(r.bloquear, true, p);
  }
  assert.equal(decidir(evento('Write', { file_path: 'C:\\r\\valdren\\src\\a.cs' }, ctx.raiz), missao, ctx).bloquear, false);
  assert.equal(decidir(evento('Write', { file_path: 'c:\\R\\VALDREN\\src\\a.cs' }, ctx.raiz), missao, ctx).bloquear, false);
});

test('normalizarCaminho', () => {
  assert.equal(normalizarCaminho('../b', '/r/valdren/a'), '/r/valdren/b');
  assert.equal(normalizarCaminho('C:\\X\\y', 'c:/'), 'c:/X/y');
  assert.equal(normalizarCaminho('/c/x/y', 'c:/'), 'c:/x/y');
  assert.equal(normalizarCaminho('/c/x/y', '/r'), '/c/x/y');
  assert.equal(normalizarCaminho('./a/./b/../c', '/r'), '/r/a/c');
  assert.equal(normalizarCaminho('a', 'C:\\r'), 'c:/r/a');
  assert.equal(normalizarCaminho('c:/../..', '/'), 'c:/');
});

test('dentro', () => {
  assert.equal(dentro('/r/valdren/a', '/r/valdren'), true);
  assert.equal(dentro('/r/valdren', '/r/valdren'), true);
  assert.equal(dentro('/r/valdren2/a', '/r/valdren'), false);
  assert.equal(dentro('C:\\R\\Valdren\\a', 'c:/r/valdren'), true);
  assert.equal(dentro('/R/valdren/a', '/r/valdren'), false);
});

test('ehSegredo e ehProtegido', () => {
  for (const p of ['.env', 'a/.env.prod', 'k.key', 'x.pfx', 'secrets/a', 'a/secrets.json', 'a/credenciais/b']) {
    assert.equal(ehSegredo(p), true, p);
  }
  for (const p of ['src/env.cs', 'a/environment.md', 'a/monkey.cs']) assert.equal(ehSegredo(p), false, p);
  assert.equal(ehProtegido('/r/.claude/state/x'), false);
  assert.equal(ehProtegido('/r/.claude/hooks/x'), true);
  assert.equal(ehProtegido('/r/.claude/state/y/.claude/hooks/x'), true);
  assert.equal(ehProtegido('/r/.github/workflows/a.yml'), true);
  assert.equal(ehProtegido('/r/src/a'), false);
});

test('todo motivo começa com o prefixo e termina com a frase da barreira', () => {
  const r = bloqueio('teste');
  assert.equal(r.bloquear, true);
  assert.ok(r.motivo.startsWith('Bloqueado pela esteira: '));
  assert.ok(r.motivo.endsWith(FRASE));
  const d = decidir(evento('Write', { file_path: '/tmp/x' }, '/r/valdren'), missao, { raiz: '/r/valdren' });
  assert.ok(d.motivo.startsWith('Bloqueado pela esteira: '));
  assert.ok(d.motivo.endsWith(FRASE));
  const p = decidir(evento('Write', { file_path: '/r/valdren/.claude/a' }, '/r/valdren'), missao, { raiz: '/r/valdren' });
  assert.ok(p.motivo.includes('a missão não altera .claude/ nem .github/workflows/'));
});

function rodar(arquivoConteudo, evt) {
  const dir = mkdtempSync(join(tmpdir(), 'guarda-'));
  try {
    const arquivo = join(dir, 'missao.json');
    if (arquivoConteudo !== null) writeFileSync(arquivo, arquivoConteudo);
    return spawnSync(process.execPath, [script], {
      input: JSON.stringify(evt),
      encoding: 'utf8',
      env: { ...process.env, MISSAO_STATE_FILE: arquivo, CLAUDE_PROJECT_DIR: '/r/valdren' },
    });
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

test('script: estado ilegível bloqueia com código 2', () => {
  const r = rodar('{', evento('Read', { file_path: '/r/valdren/src/a.cs' }, '/r/valdren'));
  assert.equal(r.status, 2);
  assert.match(r.stderr, /erro interno da guarda/);
  assert.match(r.stderr, /rm /);
});

test('script: sem arquivo de estado sai com código 0', () => {
  const r = rodar(null, evento('Write', { file_path: '/r/valdren/.claude/x' }, '/r/valdren'));
  assert.equal(r.status, 0);
  assert.equal(r.stderr, '');
});

test('script: missão ativa bloqueia com código 2 e motivo no stderr', () => {
  const r = rodar(JSON.stringify(missao), evento('Write', { file_path: '/r/valdren/.claude/x' }, '/r/valdren'));
  assert.equal(r.status, 2);
  assert.ok(r.stderr.startsWith('Bloqueado pela esteira: '));
});

test('script: missão ativa libera escrita comum com código 0', () => {
  const r = rodar(JSON.stringify(missao), evento('Write', { file_path: '/r/valdren/src/a.cs' }, '/r/valdren'));
  assert.equal(r.status, 0);
});

test('script: entrada que não é JSON com missão presente bloqueia', () => {
  const dir = mkdtempSync(join(tmpdir(), 'guarda-'));
  try {
    const arquivo = join(dir, 'missao.json');
    writeFileSync(arquivo, JSON.stringify(missao));
    const r = spawnSync(process.execPath, [script], { input: 'lixo', encoding: 'utf8', env: { ...process.env, MISSAO_STATE_FILE: arquivo } });
    assert.equal(r.status, 2);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('Windows: desvios de normalização (ponto final, 8.3, ADS) bloqueiam', () => {
  const ctx = { raiz: 'C:\\r\\valdren' };
  const d = (f, p) => decidir(evento(f, { file_path: p }, ctx.raiz), missao, ctx).bloquear;
  assert.equal(d('Write', 'C:\\r\\valdren\\.claude.\\hooks\\x.mjs'), true);
  assert.equal(d('Write', 'C:\\r\\valdren\\CLAUDE~1\\hooks\\x.mjs'), true);
  assert.equal(d('Write', 'C:\\r\\valdren\\.github\\workflows.\\ci.yml'), true);
  assert.equal(d('Read', 'C:\\r\\valdren\\.env::$DATA'), true);
  assert.equal(d('Read', 'C:\\r\\valdren\\a\\b.pem.'), true);
  assert.equal(d('Write', 'C:\\r\\valdren\\src\\a.cs'), false);
});

test('Grep e Glob: globs que escondem o nome do segredo bloqueiam', () => {
  const d = (f, e) => decidir(evento(f, e, '/r/valdren'), missao, { raiz: '/r/valdren' }).bloquear;
  assert.equal(d('Grep', { pattern: 'KEY', glob: '*.{pem,key}' }), true);
  assert.equal(d('Grep', { glob: '.e[n]v*' }), true);
  assert.equal(d('Glob', { pattern: '**/id_r[s]a*' }), true);
  assert.equal(d('Glob', { pattern: '**/*.cs' }), false);
  assert.equal(d('Grep', { pattern: 'Jogador', glob: '**/*.{cs,gd}' }), false);
});

test('ehSegredo: chaves SSH privadas e .p12', () => {
  assert.equal(ehSegredo('/Users/x/.ssh/id_rsa'), true);
  assert.equal(ehSegredo('/Users/x/.ssh/id_ed25519'), true);
  assert.equal(ehSegredo('/Users/x/.ssh/id_ecdsa'), true);
  assert.equal(ehSegredo('/Users/x/.ssh/id_rsa.pub'), false);
  assert.equal(ehSegredo('a/b.p12'), true);
});

test('Windows: segmento só de pontos/espaços não deixa o ".." subir a mais', () => {
  const ctx = { raiz: 'C:\\r\\valdren' };
  const d = (p) => decidir(evento('Write', { file_path: p }, ctx.raiz), missao, ctx).bloquear;
  assert.equal(d('C:\\r\\valdren\\.claude\\...\\..\\hooks\\x.mjs'), true);
  assert.equal(d('C:\\r\\valdren\\.claude\\ \\..\\hooks\\x.mjs'), true);
  assert.equal(d('C:\\r\\valdren\\.github\\workflows\\. .\\..\\ci.yml'), true);
});

test('Grep e Glob: expansão de chaves, sem falsos positivos, e path fora da raiz', () => {
  const d = (f, e) => decidir(evento(f, e, '/r/valdren'), missao, { raiz: '/r/valdren' }).bloquear;
  assert.equal(d('Grep', { pattern: 'x', glob: '*.{pem,key}' }), true);
  assert.equal(d('Grep', { pattern: 'x', glob: '*.{cs,key}' }), true);
  assert.equal(d('Grep', { pattern: 'x', glob: '.e[n]v*' }), true);
  assert.equal(d('Glob', { pattern: '**/Keyboard*.cs' }), false);
  assert.equal(d('Grep', { pattern: 'x', glob: '**/monkey*.cs' }), false);
  assert.equal(d('Grep', { pattern: 'x', path: '/r/valdren/src/environment' }), false);
  assert.equal(d('Glob', { pattern: '**/*.cs' }), false);
  assert.equal(d('Grep', { pattern: 'x', path: '/Users/x/.ssh' }), true);
  assert.equal(d('Glob', { pattern: '*', path: '/tmp' }), true);
});
