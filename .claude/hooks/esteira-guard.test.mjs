import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, writeFileSync, rmSync, symlinkSync } from 'node:fs';
import { tmpdir, homedir } from 'node:os';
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
  segmentar,
} from './esteira-guard.mjs';

const script = join(dirname(fileURLToPath(import.meta.url)), 'esteira-guard.mjs');
const FRASE = 'Barreira da missão: não contorne nem desative; devolva `RESULTADO: bloqueado` citando esta mensagem.';

// No Windows, a guarda lê "/r/..." como a unidade r: e compara caminhos sem caixa.
const WINDOWS = process.platform === 'win32';

// No Windows, criar link simbólico exige o Modo de Desenvolvedor (ou administrador).
function podeCriarLink() {
  const pasta = mkdtempSync(join(tmpdir(), 'guarda-sonda-'));
  try {
    symlinkSync('.', join(pasta, 'l'));
    return true;
  } catch (e) {
    if (e.code === 'EPERM') return false;
    throw e;
  } finally {
    rmSync(pasta, { recursive: true, force: true });
  }
}
const SEM_LINK = !podeCriarLink() && 'sem permissão para criar link simbólico (ligue o Modo de Desenvolvedor no Windows)';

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

  test(`[${nome}] Bash comum, MCP github e ferramentas não tratadas liberam`, () => {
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
  assert.equal(normalizarCaminho('../b', '/r/valdren/a'), WINDOWS ? 'r:/valdren/b' : '/r/valdren/b');
  assert.equal(normalizarCaminho('C:\\X\\y', 'c:/'), 'c:/X/y');
  assert.equal(normalizarCaminho('/c/x/y', 'c:/'), 'c:/x/y');
  assert.equal(normalizarCaminho('/c/x/y', '/r'), WINDOWS ? 'c:/x/y' : '/c/x/y');
  assert.equal(normalizarCaminho('./a/./b/../c', '/r'), WINDOWS ? 'r:/a/c' : '/r/a/c');
  assert.equal(normalizarCaminho('a', 'C:\\r'), 'c:/r/a');
  assert.equal(normalizarCaminho('c:/../..', '/'), 'c:/');
});

test('dentro', () => {
  assert.equal(dentro('/r/valdren/a', '/r/valdren'), true);
  assert.equal(dentro('/r/valdren', '/r/valdren'), true);
  assert.equal(dentro('/r/valdren2/a', '/r/valdren'), false);
  assert.equal(dentro('C:\\R\\Valdren\\a', 'c:/r/valdren'), true);
  assert.equal(dentro('/R/valdren/a', '/r/valdren'), WINDOWS);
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
  assert.equal(ehSegredo('/Users/x/.ssh/id_rsa.pub'), true); // C5: toda a pasta .ssh/ é segredo
  assert.equal(ehSegredo('docs/id_rsa.pub'), false);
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

// ---------- Tarefa 4: regras do Bash ----------

test('Grep/Glob: path com ~ bloqueia', () => {
  const d = (f, e) => decidir(evento(f, e, '/r/valdren'), missao, { raiz: '/r/valdren' }).bloquear;
  assert.equal(d('Grep', { pattern: 'x', path: '~/.ssh' }), true);
  assert.equal(d('Glob', { pattern: '*', path: '~' }), true);
});

test('Grep/Glob: expansão de chaves truncada falha fechada', () => {
  const d = (f, e) => decidir(evento(f, e, '/r/valdren'), missao, { raiz: '/r/valdren' }).bloquear;
  assert.equal(d('Grep', { pattern: 'x', glob: `*{.cs,.key}{${','.repeat(64)}}` }), true);
  assert.equal(d('Grep', { pattern: 'x', glob: '{a}{a}{a}{a}{a}{a}{a}{a}*.{pem,x}' }), true);
  assert.equal(d('Glob', { pattern: '{a}{a}{a}{a}{a}{a}{a}{a}*.{pem,x}' }), true);
});

test('segmentar: operadores, aspas, barra invertida, redirecionamentos e substituições', () => {
  assert.equal(segmentar('a && b | c; d').length, 4);
  assert.deepEqual(segmentar('echo "a && b"'), [['echo', 'a && b']]);
  assert.deepEqual(segmentar("echo 'x;y' a\\ b"), [['echo', 'x;y', 'a b']]);
  assert.deepEqual(segmentar('a || b & c\nd'), [['a'], ['b'], ['c'], ['d']]);
  assert.deepEqual(segmentar('echo x>.env'), [['echo', 'x', '>', '.env']]);
  assert.deepEqual(segmentar('echo x >> a 2> b 2>&1'), [['echo', 'x', '>>', 'a', '2>', 'b', '2>&1']]);
  const s = segmentar('echo $(gh auth token) `ls -a`');
  assert.ok(s.some((c) => c[0] === 'gh' && c[1] === 'auth'));
  assert.ok(s.some((c) => c[0] === 'ls' && c[1] === '-a'));
  assert.ok(segmentar('echo "v=$(cat .env)"').some((c) => c[0] === 'cat' && c[1] === '.env'));
  assert.deepEqual(segmentar("echo 'a $(gh) b'"), [['echo', 'a $(gh) b']]);
  assert.deepEqual(segmentar('echo a # gh pr list'), [['echo', 'a']]);
  assert.deepEqual(segmentar('(cd x && ls)'), [['cd', 'x'], ['ls']]);
});

test('segmentar: heredoc é dado, não comando', () => {
  const s = segmentar("git commit -m \"$(cat <<'EOF'\nIt's gh pr list\nEOF\n)\" && git log");
  assert.ok(!s.some((c) => c[0] === 'gh'));
  assert.ok(s.some((c) => c[0] === 'git' && c[1] === 'log'));
  assert.ok(s.some((c) => c[0] === 'cat'));
  const t = segmentar('cat <<EOF > a.txt\n$(gh auth token)\nEOF');
  assert.ok(t.some((c) => c[0] === 'gh'));
});

const missao12 = { ...missao, issue: 12 };

for (const { nome, raiz, sep } of raizes) {
  const c = (rel) => caminho(raiz, sep, rel);
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando, extra) => assert.equal(bash(comando, extra), true, comando);
  const libera = (comando, extra) => assert.equal(bash(comando, extra), false, comando);

  test(`[${nome}] Bash sem missão libera tudo`, () => {
    const r = decidir({ tool_name: 'Bash', tool_input: { command: 'gh pr list; git push --force origin main' }, cwd: raiz }, null, { raiz });
    assert.deepEqual(r, LIBERA);
  });

  test(`[${nome}] Bash: gh bloqueia`, () => {
    bloqueia('gh pr list');
    bloqueia('/usr/local/bin/gh.exe api x');
    bloqueia('echo $(gh auth token)');
    bloqueia('FOO=1 gh api x');
    bloqueia('env -i gh api x');
    bloqueia('bash -c "gh pr list"');
    const r = decidir({ tool_name: 'Bash', tool_input: { command: 'gh pr list' }, cwd: raiz }, missao12, { raiz });
    assert.ok(r.motivo.includes('o CLI gh não é usado na missão; GitHub só pelo MCP'));
    assert.ok(r.motivo.startsWith('Bloqueado pela esteira: '));
    assert.ok(r.motivo.endsWith(FRASE));
  });

  test(`[${nome}] Bash: segredos bloqueiam`, () => {
    bloqueia('cat .env');
    bloqueia('echo x > .env');
    bloqueia('cp a credenciais/b');
    bloqueia('cat ~/.ssh/id_rsa');
    bloqueia('cat *.{pem,x}');
    bloqueia('node a.mjs --arquivo=.env');
    libera('cat src/env.cs');
  });

  test(`[${nome}] Bash: escrita em .claude/ e .github/workflows bloqueia`, () => {
    bloqueia('echo x > .claude/hooks/a.mjs');
    bloqueia('tee .github/workflows/ci.yml');
    bloqueia('sed -i s/a/b/ .claude/agents/x.md');
    bloqueia('sed -i.bak s/a/b/ .claude/agents/x.md');
    bloqueia('cp x .claude/settings.json');
    bloqueia('mv .claude/hooks/esteira-guard.mjs /tmp/x');
    bloqueia('rm .claude/hooks/esteira-guard.mjs');
    bloqueia(`echo x > ${c('.claude/hooks/a.mjs')}`.replace(/\\/g, '\\\\'));
    bloqueia('cd .claude/hooks && echo x > a.mjs');
    bloqueia('cd .claude; echo x > hooks/a.mjs');
    bloqueia('echo x | tee -a .claude/hooks/a.mjs');
    bloqueia('git checkout develop -- .claude/hooks/esteira-guard.mjs');
    bloqueia('echo x > .claude/state/a.json'); // C3: fora de planos/ e evidencias/
    libera('cat .claude/hooks/esteira-guard.mjs');
    libera('cp .claude/agents/x.md /tmp/x.md');
    libera('echo x > src/a.cs 2>&1');
  });

  test(`[${nome}] Bash: o arquivo de estado da missão e o .git/config são protegidos`, () => {
    bloqueia('rm .claude/state/missao.json');
    bloqueia('echo {} > .claude/state/missao.json');
    bloqueia('echo "[alias]" >> .git/config');
    bloqueia('rm -rf .claude/state/*');
    bloqueia('rm -rf .claude/state');
    assert.equal(dec12Write(raiz, c('.claude/state/missao.json')), true);
  });

  test(`[${nome}] Bash: rm recursivo e forçado`, () => {
    libera('rm -rf .worktrees/feature-12-x');
    libera('rm -rf .claude/state/planos');
    bloqueia('rm -rf src');
    bloqueia('rm -fr /');
    bloqueia('rm -r -f ..');
    bloqueia('rm --recursive --force src');
    bloqueia('rm -rf .worktrees');
    bloqueia('rm -rf .worktrees/$X/../../src');
    bloqueia('rm -rf .worktrees/{a,../../src}');
    libera('rm -rf .worktrees/{a,b}');
    bloqueia('cd .worktrees/feature-12-x && rm -rf build');
    bloqueia('cd $X && rm -rf a');
    libera('rm a.txt');
    libera('rm -r src/tmp');
  });

  test(`[${nome}] Bash: git push só da branch da missão`, () => {
    libera('git push -u origin feature/12-movimento');
    libera('git push origin fix/12-x');
    libera('git push --set-upstream origin feature/12-a-b');
    for (const cmd of [
      'git push',
      'git push origin develop',
      'git push origin HEAD:develop',
      'git push origin feature/12-x:main',
      'git push origin +feature/12-x',
      'git push --force origin feature/12-x',
      'git push -f origin feature/12-x',
      'git push --force-with-lease origin feature/12-x',
      'git push origin feature/13-x',
      'git push origin feature/120-x',
      'git push upstream feature/12-x',
      'git push --all',
      'git push --mirror origin',
      'git push --tags origin feature/12-x',
      'git push --delete origin feature/12-x',
      'git push origin feature/12-x feature/12-y',
      'git push origin :feature/12-x',
      'git push origin Feature/12-X',
      'git -C ../outro push origin feature/12-x:develop',
      'git -c alias.p=push p',
      'git config alias.p push',
      'git config --global alias.p "push origin HEAD:develop"',
      'git config remote.origin.push refs/heads/feature/12-x:refs/heads/develop',
      'git -c remote.origin.push=x push origin feature/12-x',
      'GIT_CONFIG_COUNT=1 GIT_CONFIG_KEY_0=alias.p GIT_CONFIG_VALUE_0=push git p',
      'git remote set-url origin x',
      'cd .worktrees/feature-12-x && git push origin HEAD:develop',
      'bash -c "git push origin develop"',
    ]) bloqueia(cmd);
    const r = decidir({ tool_name: 'Bash', tool_input: { command: 'git push' }, cwd: raiz }, missao12, { raiz });
    assert.ok(r.motivo.includes('push só da branch da missão: git push -u origin <feature|fix>/<issue>-<slug>'));
    libera('git -C .worktrees/feature-12-x push -u origin feature/12-x');
    libera('git status && git log --oneline -3');
    bloqueia('git config user.name');
    libera('git remote -v');
  });

  test(`[${nome}] Bash: git reset --hard e git clean -f só em worktree`, () => {
    libera('git reset --hard', { cwd: c('.worktrees/feature-12-x') });
    bloqueia('git reset --hard');
    bloqueia('git reset --hard', { cwd: c('.worktrees') });
    libera('git -C .worktrees/feature-12-x reset --hard origin/feature/12-x');
    libera('git reset --soft HEAD~1');
    bloqueia('git clean -fdx');
    libera('git clean -fd', { cwd: c('.worktrees/feature-12-x') });
  });

  test(`[${nome}] Bash: só o vigia controla a missão`, () => {
    bloqueia('node .claude/hooks/missao-state.mjs desativar', { agent_id: 'a1' });
    bloqueia('node .claude/hooks/missao-state.mjs ativar 13', { agent_id: 'a1' });
    bloqueia('node .claude/hooks/missao-state.mjs aprovar-sha abc', { agent_id: 'a1' });
    bloqueia(`node --no-warnings ${c('.claude/hooks/missao-state.mjs').replace(/\\/g, '/')} desativar`, { agent_id: 'a1' });
    bloqueia('node -e "import(\'./.claude/hooks/missao-state.mjs\').then((m) => m.desativar())"', { agent_id: 'a1' });
    libera('node .claude/hooks/missao-state.mjs desativar');
    libera('node .claude/hooks/missao-state.mjs desativar', { agent_id: '' });
    libera('node .claude/hooks/missao-state.mjs status', { agent_id: 'a1' });
  });
}

function dec12Write(raiz, arquivo) {
  return decidir({ tool_name: 'Write', tool_input: { file_path: arquivo }, cwd: raiz }, { ...missao, issue: 12 }, { raiz }).bloquear;
}

test('Bash: globs são expandidos contra o disco nos destinos de escrita e remoção', () => {
  const raiz = mkdtempSync(join(tmpdir(), 'guarda-raiz-'));
  try {
    for (const rel of ['.claude/hooks/a.mjs', '.claude/state/missao.json', 'src/a.o', '.worktrees/feature-12-x/f']) {
      const alvo = join(raiz, ...rel.split('/'));
      mkdirSync(dirname(alvo), { recursive: true });
      writeFileSync(alvo, '');
    }
    const bash = (comando) => decidir({ tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz }, { ...missao, issue: 12 }, { raiz }).bloquear;
    assert.equal(bash('rm .c*/hooks/*'), true);
    assert.equal(bash('rm .claude/state/*'), true);
    assert.equal(bash('mv .claude/st?te /tmp/x'), true);
    assert.equal(bash('rm src/*.o'), false);
    // `*` sozinho pode casar `secrets` ou `chave.pem`: bloqueia (regra do glob que pode casar segredo).
    assert.equal(bash('rm -rf .worktrees/*'), true);
    assert.equal(bash('rm -rf .worktrees/feature-12-*'), false);
  } finally {
    rmSync(raiz, { recursive: true, force: true });
  }
});

// ---------- Tarefa 4, correção (rodada 1) ----------

for (const { nome, raiz, sep } of raizes) {
  const c = (rel) => caminho(raiz, sep, rel);
  const dec = (ferramenta, entrada) => decidir(evento(ferramenta, entrada, raiz), missao12, { raiz }).bloquear;
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando, extra) => assert.equal(bash(comando, extra), true, comando);
  const libera = (comando, extra) => assert.equal(bash(comando, extra), false, comando);

  test(`[${nome}] Write/Edit em .git/config e .git/hooks bloqueiam`, () => {
    assert.equal(dec('Edit', { file_path: c('.git/config') }), true);
    assert.equal(dec('Write', { file_path: c('.git/hooks/pre-commit') }), true);
    assert.equal(dec('Write', { file_path: c('.git/worktrees/feature-12-x/config.worktree') }), true);
    assert.equal(dec('Write', { file_path: c('.git/worktrees/feature-12-x/hooks/pre-push') }), true);
    assert.equal(dec('Write', { file_path: c('src/a.cs') }), false);
    bloqueia('echo x > .git/hooks/pre-commit');
    bloqueia('cp x .git/hooks/pre-push');
  });

  test(`[${nome}] aspas $'…' e $"…" não escondem o comando`, () => {
    bloqueia("$'git' push origin develop");
    bloqueia('$"git" push origin HEAD:develop');
    bloqueia("$'gh' pr list");
    bloqueia("cat $'.env'");
    bloqueia("echo x > $'.claude/hooks/a.mjs'");
    bloqueia("cat $'\\x2eenv'");
    bloqueia('$X push origin develop');
    bloqueia('$(echo git) push origin develop');
    libera("echo $'a b'");
  });

  test(`[${nome}] prefixos desconhecidos não escondem git nem gh`, () => {
    bloqueia('watch -n 999 git push origin develop');
    bloqueia('setsid git push origin develop');
    bloqueia('stdbuf -o0 git push origin develop');
    bloqueia('caffeinate -i git push origin develop');
    bloqueia('setsid gh pr list');
    libera('echo git');
    libera('grep git x');
    libera('setsid git push -u origin feature/12-x');
  });

  test(`[${nome}] subagente não registra PR; renovar e status liberam`, () => {
    bloqueia('node .claude/hooks/missao-state.mjs registrar-pr 5', { agent_id: 'a1' });
    libera('node .claude/hooks/missao-state.mjs renovar', { agent_id: 'a1' });
    libera('node .claude/hooks/missao-state.mjs status', { agent_id: 'a1' });
    libera('node .claude/hooks/missao-state.mjs registrar-pr 5');
  });

  test(`[${nome}] shell lendo da entrada padrão bloqueia`, () => {
    bloqueia('echo "git push origin develop" | bash');
    bloqueia('bash <<< "git push origin develop"');
    bloqueia('sh -s');
    bloqueia('zsh');
    libera('bash scripts/build.sh');
    libera('bash -c "echo oi"');
  });

  test(`[${nome}] git config: edição bloqueia, leitura libera`, () => {
    bloqueia('git config -e');
    bloqueia('git config --edit');
    bloqueia('git config -f .git/config user.name x');
    bloqueia('git config --file=x a.b c');
    bloqueia('GIT_EDITOR=vim git commit');
    bloqueia('EDITOR=x git rebase -i HEAD~2');
    bloqueia('VISUAL=x git config --edit');
    libera('git config --get remote.origin.url');
    libera('git config --get-all remote.origin.push');
    libera('git config --list');
    libera('git config -l');
    bloqueia('git config user.email x');
    bloqueia('git config remote.origin.push x');
  });
}

// ---------- Tarefa 4, correção (rodada 2) ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando, extra) => assert.equal(bash(comando, extra), true, comando);
  const libera = (comando, extra) => assert.equal(bash(comando, extra), false, comando);

  test(`[${nome}] git config: só as formas de leitura exatas liberam`, () => {
    bloqueia('git config remote.origin.push refs/heads/x:refs/heads/develop --get');
    bloqueia('git config --get remote.origin.push refs/heads/x');
    bloqueia('git config user.email x');
    bloqueia('git config --unset user.email');
    libera('git config --get remote.origin.url');
    libera('git config --get-all remote.origin.push');
    libera('git config --get-regexp ^remote');
    libera('git config get user.name');
    libera('git config --list');
    libera('git config -l');
    libera('git config --global --show-origin --list');
    libera('git config --local --get user.name');
  });

  test(`[${nome}] comando escondido em string atrás de prefixo bloqueia`, () => {
    bloqueia('setsid bash -c "git push origin develop"');
    bloqueia('watch "git push origin develop"');
    bloqueia('echo "git push origin develop" | setsid bash');
    bloqueia('caffeinate sh -c "gh pr list"');
    bloqueia('nohup setsid "gh api x"');
    bloqueia('watch git log -m "x; git push origin develop"');
  });

  test(`[${nome}] mensagem de commit é dado, não comando`, () => {
    libera('git commit -m "corrige git push"');
    libera('git commit -m "git push origin develop quebrava"');
    libera('git commit --message="git push origin develop"');
    libera("git commit -m \"$(cat <<'EOF'\nCorrige o git push origin develop\n\ngh pr list não é usado\nEOF\n)\"");
    libera('git commit -F /tmp/msg.txt');
  });

  test(`[${nome}] ganchos e chaves perigosas do git em -c e --config-env`, () => {
    bloqueia('git -c core.hooksPath=/tmp/h commit -m x');
    bloqueia('git config core.hooksPath /tmp/h');
    bloqueia('git -c core.sshCommand=x fetch');
    bloqueia('git -c filter.a.clean=x add .');
    bloqueia('git -c credential.helper=x fetch');
    bloqueia('git -c diff.external=x diff');
    bloqueia('git -c sequence.editor=x rebase -i HEAD~1');
    bloqueia('git --config-env=core.pager=X log');
    bloqueia('git --config-env core.fsmonitor=X status');
    libera('git -c user.name=x commit -m y');
    libera('git -c color.ui=false log');
  });
}

// ---------- Tarefa 4, correção (rodada 3) ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] palavra com espaço ou metacaractere é reavaliada como comando`, () => {
    bloqueia('watch "{ git push origin develop; }"');
    bloqueia('watch "if true; then git push origin develop; fi"');
    bloqueia('watch "FOO=1 git push origin develop"');
    bloqueia('watch "/usr/bin/git push origin develop"');
    bloqueia('watch "exec git push origin develop"');
    bloqueia('watch "! git push origin develop"');
    bloqueia('watch "nice git push origin develop"');
    bloqueia('watch "$(echo git) push origin develop"');
    bloqueia('watch "rm -rf src"');
    libera('echo "olá mundo"');
    libera('dotnet test --logger "console;verbosity=normal"');
    libera("git commit -m \"$(cat <<'EOF'\nCorrige o git push origin develop\nEOF\n)\"");
    libera('git commit -m "corrige git push"');
    libera('echo "Build: $(git rev-parse HEAD)"'); // echo imprime; a substituição em si é avaliada
    bloqueia('echo "$(git push origin develop)"');
    bloqueia('cd "$(git rev-parse --show-toplevel)" && ls'); // C4a: substituição em argumento
    libera('git log --format="%H %s" -3');
  });

  test(`[${nome}] aninhamento além do limite bloqueia`, () => {
    let cmd = 'echo oi';
    for (let n = 0; n < 8; n++) cmd = `bash -c ${JSON.stringify(cmd)}`;
    bloqueia(cmd);
  });
}

// ---------- GitHub MCP ----------

const SHA = 'a'.repeat(40);
const missaoGh = { ...missao, prs: [{ numero: 7, base: 'develop' }], shaAprovado: SHA };
const ctxGh = { raiz: '/r/valdren' };
const REPO_OK = { owner: 'lucas-eedu', repo: 'valdren' };
const gh = (metodo, entrada, m = missaoGh) =>
  decidir(evento(`mcp__github__${metodo}`, entrada, '/r/valdren'), m, ctxGh).bloquear;
const merge = (extra, m = missaoGh) =>
  gh('merge_pull_request', { ...REPO_OK, pullNumber: 7, merge_method: 'squash', expectedHeadSha: SHA, ...extra }, m);

test('[github] leitura libera em qualquer repositório', () => {
  const outro = { owner: 'outro', repo: 'x' };
  for (const m of ['issue_read', 'list_issues', 'search_code', 'projects_list', 'projects_get', 'actions_get',
    'actions_list', 'pull_request_read', 'get_file_contents']) {
    assert.equal(gh(m, outro), false, m);
  }
});

test('[github] escrita só em lucas-eedu/valdren, sem diferenciar maiúsculas', () => {
  assert.equal(gh('add_issue_comment', REPO_OK), false);
  assert.equal(gh('add_issue_comment', { owner: 'lucas-eedu', repo: 'clickfin' }), true);
  assert.equal(gh('add_issue_comment', { owner: 'Lucas-EEDU', repo: 'Valdren' }), false);
  assert.equal(gh('add_issue_comment', { repo: 'valdren' }), true);
  assert.equal(gh('add_issue_comment', { owner: 'lucas-eedu' }), true);
  assert.equal(gh('add_issue_comment', {}), true);
  for (const m of ['issue_write', 'update_issue_comment', 'sub_issue_write', 'pull_request_review_write',
    'add_comment_to_pending_review', 'add_reply_to_pull_request_comment', 'update_pull_request_branch']) {
    assert.equal(gh(m, REPO_OK), false, m);
    assert.equal(gh(m, { owner: 'x', repo: 'valdren' }), true, m);
  }
});

test('[github] create_pull_request e update_pull_request exigem base develop', () => {
  assert.equal(gh('create_pull_request', { ...REPO_OK, base: 'develop' }), false);
  assert.equal(gh('create_pull_request', { ...REPO_OK, base: 'main' }), true);
  assert.equal(gh('create_pull_request', REPO_OK), true);
  assert.equal(gh('update_pull_request', REPO_OK), false);
  assert.equal(gh('update_pull_request', { ...REPO_OK, base: 'develop' }), false);
  assert.equal(gh('update_pull_request', { ...REPO_OK, base: 'main' }), true);
  assert.equal(gh('update_pull_request', { owner: 'x', repo: 'valdren' }), true);
});

test('[github] merge_pull_request: só com PR registrado, squash e SHA aprovado', () => {
  assert.equal(merge({}), false);
  assert.equal(merge({ expectedHeadSha: undefined }), true);
  assert.equal(merge({ expectedHeadSha: 'b'.repeat(40) }), true);
  assert.equal(merge({ pullNumber: 8 }), true);
  assert.equal(merge({ merge_method: 'merge' }), true);
  assert.equal(merge({ merge_method: 'rebase' }), true);
  assert.equal(merge({}, { ...missaoGh, shaAprovado: null }), true);
  assert.equal(merge({ expectedHeadSha: null }, { ...missaoGh, shaAprovado: null }), true);
  assert.equal(merge({ repo: 'clickfin' }), true);
  assert.equal(merge({ owner: 'outro' }), true);
  assert.equal(merge({ owner: 'Lucas-EEDU', repo: 'Valdren' }), false);
});

test('[github] projects_write', () => {
  const p = { owner: 'lucas-eedu', project_number: 1 };
  assert.equal(gh('projects_write', { ...p, method: 'create_project' }), true);
  assert.equal(gh('projects_write', { ...p, method: 'update_project_item' }), false);
  assert.equal(gh('projects_write', { method: 'update_project_item', owner: 'lucas-eedu' }), true);
  assert.equal(gh('projects_write', { ...p, method: 'update_project_item', project_number: 2 }), true);
  assert.equal(gh('projects_write', { ...p, method: 'update_project_item', owner: 'outro' }), true);
  assert.equal(gh('projects_write', { method: 'update_project_item', project_number: 1 }), true);
});

test('[github] métodos de escrita não listados e desconhecidos bloqueiam', () => {
  for (const m of ['push_files', 'create_branch', 'create_or_update_file', 'delete_file', 'create_repository',
    'fork_repository', 'actions_run_trigger', 'metodo_novo_qualquer']) {
    assert.equal(gh(m, REPO_OK), true, m);
  }
});

test('[github] sem missão libera tudo', () => {
  assert.deepEqual(decidir(evento('mcp__github__push_files', REPO_OK, '/r/valdren'), null, ctxGh), LIBERA);
});

test('[github] rodada 1: leitura explícita, números estritos, projects_write, SHA, outro servidor', () => {
  assert.equal(gh('mark_all_notifications_read', {}), true);
  assert.equal(gh('issue_read', {}), false);
  assert.equal(gh('pull_request_read', {}), false);
  assert.equal(merge({ pullNumber: '7' }), false);
  for (const v of ['0x7', [7], '', 7.5, -7, ' 7']) assert.equal(merge({ pullNumber: v }), true, String(v));
  assert.equal(merge({}, { ...missaoGh, prs: [{ numero: '0x7', base: 'develop' }] }), true);
  const p = { owner: 'lucas-eedu', method: 'update_project_item' };
  assert.equal(gh('projects_write', { ...p, project_number: '1' }), false);
  assert.equal(gh('projects_write', { ...p, project_number: [1] }), true);
  assert.equal(gh('projects_write', { ...p, project_number: '' }), true);
  for (const m of ['add_project_item', 'delete_project_item']) {
    assert.equal(gh('projects_write', { ...p, method: m, project_number: 1 }), false, m);
  }
  assert.equal(gh('projects_write', { ...p, method: 'delete_project_view', project_number: 1 }), true);
  assert.equal(gh('projects_write', { owner: 'lucas-eedu', project_number: 1 }), true);
  assert.equal(merge({ expectedHeadSha: SHA.toUpperCase() }), true);
  const ext = decidir(evento('mcp__plugin_x_github__create_pull_request', { ...REPO_OK, base: 'develop' }, '/r/valdren'), missaoGh, ctxGh);
  assert.equal(ext.bloquear, true);
  assert.equal(decidir(evento('mcp__plugin_x_github__create_pull_request', {}, '/r/valdren'), null, ctxGh).bloquear, false);
});

// ---------- Revisão final ----------

for (const { nome, raiz, sep } of raizes) {
  const c = (rel) => caminho(raiz, sep, rel);
  const dec = (ferramenta, entrada) => decidir(evento(ferramenta, entrada, raiz), missao12, { raiz }).bloquear;
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando, extra) => assert.equal(bash(comando, extra), true, comando);
  const libera = (comando, extra) => assert.equal(bash(comando, extra), false, comando);

  test(`[${nome}] final 1: caixa no caminho do estado não abre a guarda`, () => {
    assert.equal(dec('Write', { file_path: c('.claude/STATE/missao.json') }), true);
    assert.equal(dec('Edit', { file_path: c('.Claude/state/Missao.json') }), true);
    assert.equal(dec('Write', { file_path: c('.claude/state/planos/issue-12.md') }), false);
    bloqueia('rm .claude/STATE/missao.jso?');
    bloqueia('truncate -s 0 .claude/State/m*');
    bloqueia('rm .claude/STATE/missao.json');
    bloqueia('rm -rf .claude/STATE');
    bloqueia('mv .claude/stat? /tmp/x');
    bloqueia('rm .claude/stat?/missao.json');
    bloqueia('cp x .claude/state/*.json');
    bloqueia('rm .CLAUDE/state/*');
    libera('rm .claude/state/planos/*.md');
    libera('rm -rf .claude/state/evidencias/issue-12');
    libera('echo x > .claude/state/planos/issue-12.md');
  });

  test(`[${nome}] final 1: ln com .claude/, .git/ ou fora da raiz bloqueia`, () => {
    bloqueia('ln -s ../../.claude/state .worktrees/x/s');
    bloqueia('ln -s .claude/hooks h');
    bloqueia('ln -s .claude/STATE s');
    bloqueia('ln -s /etc/passwd p');
    bloqueia('ln -s ../.git g');
    bloqueia('ln -s .git/hooks h');
    bloqueia('ln -s src/a.cs .claude/state/x');
    bloqueia('ln -s $HOME/x p');
    libera('ln a.txt b.txt');
    libera('ln -s src/a.cs .worktrees/feature-12-x/b');
  });

  test(`[${nome}] final 2: stash com não rastreados e clean fora da worktree bloqueiam`, () => {
    bloqueia('git stash -a');
    bloqueia('git stash push --all');
    bloqueia('git stash -u');
    bloqueia('git stash push --include-untracked');
    bloqueia('git stash save -ku');
    bloqueia('git -c clean.requireForce=false clean -dx');
    bloqueia('git -c clean.requireForce=false clean -d');
    bloqueia('git clean -fdx');
    bloqueia('git clean -d');
    bloqueia('git clean -n');
    bloqueia('git -C .worktrees/feature-12-x clean -fdx');
    bloqueia('git -C .worktrees/feature-12-x clean -fX');
    bloqueia('git -C .worktrees/feature-12-x --work-tree=. clean -fd');
    bloqueia('git -C .worktrees/feature-12-x --git-dir ../../.git clean -fd');
    bloqueia('GIT_WORK_TREE=. git -C .worktrees/feature-12-x clean -fd');
    bloqueia('git stash push --al');
    bloqueia('git stash push --include');
    libera('git stash');
    libera('git stash push -m "wip"');
    libera('git stash pop');
    libera('git -C .worktrees/feature-12-x clean -fd');
  });

  test(`[${nome}] final 2: subagente da esteira sem missão válida bloqueia tudo`, () => {
    const sem = (ferramenta, entrada, extra) => decidir({ ...evento(ferramenta, entrada, raiz), ...extra }, null, { raiz });
    const r = sem('Read', { file_path: c('src/a.cs') }, { agent_id: 'a1', agent_type: 'missao-executor' });
    assert.equal(r.bloquear, true);
    assert.ok(r.motivo.includes('missão inativa ou expirada; devolva RESULTADO: bloqueado'));
    assert.equal(sem('Bash', { command: 'ls' }, { agent_id: 'a1', agent_type: 'missao-testador' }).bloquear, true);
    assert.equal(sem('Read', { file_path: c('src/a.cs') }, { agent_id: 'a1', agent_type: 'general-purpose' }).bloquear, false);
    assert.equal(sem('Read', { file_path: c('src/a.cs') }, { agent_id: 'a1' }).bloquear, false);
    assert.equal(sem('Read', { file_path: c('src/a.cs') }, {}).bloquear, false);
  });

  test(`[${nome}] final 3: o pattern de conteúdo do Grep não é tratado como caminho`, () => {
    for (const p of ['\\.env|\\.pem|id_rsa', '\\.env', 'secrets', 'id_rsa', '\\.pem', 'server.key', 'PRIVATE KEY']) {
      assert.equal(dec('Grep', { pattern: p, path: c('.worktrees/x') }), false, p);
    }
    assert.equal(dec('Grep', { pattern: 'x', glob: '*.pem' }), true);
    assert.equal(dec('Grep', { pattern: 'x', path: c('.env') }), true);
    assert.equal(dec('Glob', { pattern: '**/.env*' }), true);
    assert.equal(dec('Glob', { pattern: '*', path: c('secrets') }), true);
  });
}

test('final 1: link simbólico não esconde o estado nem .claude/ em Write/Edit', { skip: SEM_LINK }, () => {
  const raiz = mkdtempSync(join(tmpdir(), 'guarda-link-'));
  try {
    mkdirSync(join(raiz, '.claude', 'state', 'planos'), { recursive: true });
    mkdirSync(join(raiz, '.claude', 'hooks'), { recursive: true });
    mkdirSync(join(raiz, '.worktrees', 'x'), { recursive: true });
    symlinkSync('../../.claude/state', join(raiz, '.worktrees', 'x', 's'));
    symlinkSync('../../.claude/hooks', join(raiz, '.worktrees', 'x', 'h'));
    symlinkSync('/etc', join(raiz, '.worktrees', 'x', 'fora'));
    const w = (rel) => decidir(
      { tool_name: 'Write', tool_input: { file_path: join(raiz, ...rel.split('/')) }, cwd: raiz },
      missao12,
      { raiz },
    ).bloquear;
    assert.equal(w('.worktrees/x/s/missao.json'), true);
    assert.equal(w('.worktrees/x/h/a.mjs'), true);
    assert.equal(w('.worktrees/x/fora/x'), true);
    assert.equal(w('.worktrees/x/s/planos/issue-12.md'), false);
    assert.equal(w('.worktrees/x/novo/a.cs'), false);
    assert.equal(w('.claude/state/planos/issue-12.md'), false);
  } finally {
    rmSync(raiz, { recursive: true, force: true });
  }
});

test('final 2: script bloqueia subagente da esteira sem estado ou com estado expirado', () => {
  const base = { ...evento('Read', { file_path: '/r/valdren/src/a.cs' }, '/r/valdren'), agent_id: 'a1' };
  assert.equal(rodar(null, { ...base, agent_type: 'missao-executor' }).status, 2);
  const expirada = JSON.stringify({ ...missao, expiraEm: '2000-01-01T00:00:00.000Z' });
  assert.equal(rodar(expirada, { ...base, agent_type: 'missao-revisor' }).status, 2);
  assert.equal(rodar(null, { ...base, agent_type: 'general-purpose' }).status, 0);
  assert.equal(rodar(null, base).status, 0);
});

// ---------- Busca no Bash (grep, egrep, fgrep, rg, ugrep, git grep): o padrão é dado ----------

for (const { nome, raiz, sep } of raizes) {
  const c = (rel) => caminho(raiz, sep, rel);
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando, extra) => assert.equal(bash(comando, extra), true, comando);
  const libera = (comando, extra) => assert.equal(bash(comando, extra), false, comando);

  test(`[${nome}] busca: padrão de segredo ou de comando é dado`, () => {
    libera("grep -nE '\\.env|id_rsa|PRIVATE KEY' .worktrees/feature-12-x/README.md");
    libera("grep -n '\\.pem' .worktrees/feature-12-x/README.md");
    libera("egrep -n 'secrets|api[_-]?key' docs/a.md");
    libera("fgrep -n 'id_rsa' docs/a.md");
    libera("rg -n 'git push' docs");
    libera('grep -n "git push origin develop" docs/a.md');
    libera("grep -e 'bash -c' -e 'gh pr list' .worktrees/feature-12-x/README.md");
    libera("grep --regexp='rm -rf /' docs/a.md");
    libera("grep -ne'\\.env' docs/a.md");
    libera("grep -n -- '-rf .env' docs/a.md");
    libera("git -C .worktrees/feature-12-x grep -nE 'secret.*=|\\.env' -- src");
    libera("git grep -n 'git push' origin/develop -- docs");
    libera('grep -c "^Tamanho: [PMG]$" .claude/state/planos/issue-12.md');
  });

  test(`[${nome}] busca recursiva: subpasta libera; raiz e acima bloqueiam`, () => {
    libera('grep -rn token .worktrees/feature-12-x/src');
    libera("grep -rnE 'TOKEN|\\.env' .worktrees/feature-12-x/");
    libera('grep -Rn x docs tests src');
    libera('grep -rn x .claude/state');
    libera('rg -n x src');
    libera('grep -rn TOKEN .', { cwd: c('.worktrees/feature-12-x') });
    libera('rg TOKEN', { cwd: c('.worktrees/feature-12-x') });
    libera('grep -n x .');
    bloqueia('grep -rn TOKEN .');
    bloqueia('grep -rn TOKEN');
    bloqueia('grep -r -n TOKEN ./');
    bloqueia('grep --recursive TOKEN .');
    bloqueia('grep -d recurse TOKEN .');
    bloqueia('grep -R TOKEN ..');
    bloqueia('grep -rn TOKEN docs/..');
    bloqueia(`grep -rn TOKEN ${raiz.replace(/\\/g, '/')}`);
    bloqueia('rg TOKEN');
    bloqueia('rg TOKEN .');
    bloqueia('ugrep TOKEN .');
    bloqueia('git grep --untracked TOKEN');
    bloqueia('git grep --no-index TOKEN .');
  });

  test(`[${nome}] busca: caminhos de segredo, fora da raiz e calculados bloqueiam`, () => {
    bloqueia('grep -n x .env');
    bloqueia("grep -n '\\.env' .env.local");
    bloqueia('grep -rn x .worktrees/feature-12-x/.env');
    bloqueia('grep -f .env x.txt');
    bloqueia('grep --file=.env x.txt');
    bloqueia('grep -rn x /Users/other');
    bloqueia('grep -n x /etc/hosts');
    bloqueia('grep -n x ~/notas.txt');
    bloqueia('grep -rn x $HOME/src');
    bloqueia('grep -n x credenciais/a.txt');
    bloqueia('rg -n x secrets');
    bloqueia('git -C /Users/other grep x');
  });

  test(`[${nome}] busca: opções que executam programas bloqueiam`, () => {
    bloqueia('rg --pre cat x docs');
    bloqueia('rg --pre=cat x docs');
    bloqueia('ugrep --filter=*:cat x docs');
    bloqueia('git grep -O x');
    bloqueia('git grep --open-files-in-pager=vim x');
    bloqueia('RIPGREP_CONFIG_PATH=docs/rc rg x docs');
  });

  test(`[${nome}] busca: o padrão não esconde comandos de verdade`, () => {
    libera('echo "git push origin develop"'); // echo só imprime
    bloqueia('echo "git push origin develop" | bash');
    bloqueia('bash -c "git push origin develop"');
    bloqueia('bash -c "grep -rn x ."');
    bloqueia('grep "$(gh auth token)" docs/a.md');
    bloqueia("grep x docs/a.md | bash");
    bloqueia("grep 'x' docs/a.md && git push origin develop");
    bloqueia("watch grep 'git push origin develop' docs");
    bloqueia("xargs grep '\\.env'");
    bloqueia("grep $'\\x2eenv' docs/a.md");
  });
}

// ---------- Correção (revisão): GREP_OPTIONS e rg --hostname-bin ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] busca: GREP_OPTIONS e ambiente antes da busca não viram dado`, () => {
    bloqueia("GREP_OPTIONS='-e TOKEN' grep .env docs/a.md");
    bloqueia("GREP_OPTIONS='-e TOKEN' /usr/bin/grep .env docs/a.md");
    bloqueia("GREP_OPTIONS='-e TOKEN' command grep .env docs/a.md");
    bloqueia("export GREP_OPTIONS='-e TOKEN'; grep .env docs/a.md");
    bloqueia('export GREP_OPTIONS=-eTOKEN && grep .env docs/a.md');
    bloqueia("env GREP_OPTIONS='-e TOKEN' grep .env docs/a.md");
    bloqueia('export GREP_OPTIONS');
    bloqueia("LC_ALL=C grep '\\.env' docs/a.md");
    bloqueia("env grep '\\.env' docs/a.md");
    libera("LC_ALL=C grep 'TOKEN' docs/a.md");
    bloqueia("command grep '\\.env' docs/a.md"); // `command` fica fora da lista de leitura
  });

  test(`[${nome}] busca: rg --hostname-bin bloqueia`, () => {
    bloqueia('rg --hostname-bin x y docs');
    bloqueia('rg --hostname-bin=x y docs');
  });
}

// ---------- Correção (re-revisão): GREP_OPTIONS montado em tempo de execução ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] busca: ambiente alterado em qualquer segmento desliga o padrão como dado`, () => {
    bloqueia('X=GREP_OPT; export ${X}IONS=-eTOKEN; /usr/bin/grep .env docs/a.md');
    bloqueia('export $(printf GREP_OPT)IONS=-eTOKEN; /usr/bin/grep .env docs/a.md');
    bloqueia('declare -x ${X}IONS=-eTOKEN; /usr/bin/grep .env docs/a.md');
    bloqueia('typeset -x ${X}IONS=-eTOKEN; grep .env docs/a.md');
    bloqueia('source docs/rc; grep .env docs/a.md');
    bloqueia('. docs/rc; grep .env docs/a.md');
    bloqueia('set -a; grep .env docs/a.md');
    bloqueia("bash -c 'X=1' ; grep '\\.env' docs/a.md");
    bloqueia("grep '\\.env' docs/a.md; readonly Y=1");
    // Exemplos dos agentes, sem atribuição nem export: continuam liberados.
    libera("grep -rnE 'PRIVATE KEY|password|api[_-]?key|token|\\.env' .worktrees/feature-12-x");
    libera(`git -C .worktrees/feature-12-x diff origin/develop...${'a'.repeat(40)} | grep -nE 'PRIVATE KEY|\\.env|id_rsa'`);
    libera("grep -nE '\\.env|id_rsa|PRIVATE KEY' .worktrees/feature-12-x/README.md");
    libera("rg -n 'git push' docs");
  });
}

// ---------- Correção (re-revisão 2): padrão como dado só em comando feito de executáveis de leitura ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] busca: padrão como dado só com executáveis da lista de leitura`, () => {
    bloqueia('eval export $(printf GREP_OPT)IONS=-eTOKEN; /usr/bin/grep .env docs/a.md');
    bloqueia('for X in GREP_OPT; do eval export ${X}IONS=-eTOKEN; done; /usr/bin/grep .env docs/a.md');
    bloqueia('read X <<< GREP_OPT; eval export ${X}IONS=x; grep .env docs/a.md');
    bloqueia('setopt allexport; : ${(P)X::=-eTOKEN}; grep .env docs/a.md');
    bloqueia('xargs export x; grep .env docs/a.md');
    bloqueia('git config --get x; grep .env docs/a.md');
    bloqueia("echo x | grep '\\.env' docs/a.md");
    libera("grep -rnE 'PRIVATE KEY|token|\\.env' .worktrees/feature-12-x");
    libera("git -C .worktrees/feature-12-x diff origin/develop...abc | grep -nE 'git push|\\.env'");
    libera('grep -c x docs/a.md');
    libera("rg -n 'bash -c' .worktrees/feature-12-x/src");
    libera("cat docs/a.md | grep -n '\\.env' | sort | uniq -c | head -5");
    libera("test -f docs/a.md && grep -q 'id_rsa' docs/a.md");
    libera("git -C .worktrees/feature-12-x log --oneline | grep -c 'git push'");
  });
}

// ---------- Correção (zsh): qualificadores de glob, =(…), setopt e programas do git ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] zsh: qualificadores de glob e =(…) bloqueiam, com e sem setopt`, () => {
    for (const pre of ['', 'setopt bareglobqual; ', 'setopt extendedglob; ', 'setopt equals; ']) {
      bloqueia(`${pre}ls *(e:'git push origin HEAD:main':)`);
      bloqueia(`${pre}ls *(e:'touch Q3':)`);
      bloqueia(`${pre}ls *(#qe:'touch Q3':)`);
      bloqueia(`${pre}ls src/?(e:'touch Q3':)`);
      bloqueia(`${pre}ls x[ab](e:'touch Q3':)`);
      bloqueia(`${pre}cat =(touch Q3)`);
      bloqueia(`${pre}echo "$(ls *(e:'touch Q3':))"`);
      bloqueia(`${pre}bash -c "ls *(e:'touch Q3':)"`);
    }
  });

  test(`[${nome}] zsh: opções e módulos do shell bloqueiam`, () => {
    bloqueia('setopt bareglobqual');
    bloqueia('unsetopt nomatch');
    bloqueia('emulate sh');
    bloqueia('zmodload zsh/system');
    bloqueia('set -o extendedglob');
    bloqueia('set +o nomatch');
    bloqueia('builtin setopt equals');
    libera('set -e');
  });

  test(`[${nome}] git: programas executados pelo git não trocam, com e sem setopt`, () => {
    for (const pre of ['', 'setopt bareglobqual; ']) {
      for (const v of ['GIT_EXTERNAL_DIFF', 'GIT_PAGER', 'PAGER', 'GIT_SSH_COMMAND', 'GIT_SSH', 'GIT_ASKPASS', 'GIT_EDITOR']) {
        bloqueia(`${pre}${v}=x git diff`);
        bloqueia(`${pre}export ${v}=x; git diff`);
        bloqueia(`${pre}env ${v}=x git diff`);
      }
    }
  });

  test(`[${nome}] zsh: caminho normal continua liberado`, () => {
    libera('ls .worktrees');
    libera('test -f README.md');
    libera('ls src/*.cs');
    libera("grep -nE '(foo)*(bar)' docs/a.md");
    libera('grep -nE "a|b" docs/a.md');
    libera('echo "$(date)"'); // echo só imprime
    libera('git -C .worktrees/feature-12-x status');
    libera('git diff --stat');
    libera('cat <(git log -1)');
  });
}

// ---------- Correção (zsh, re-revisão): array options e qualificadores sem glob ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] zsh: array options e ( colado a palavra bloqueiam`, () => {
    for (const q of ['^', '#', '~']) {
      bloqueia(`options[bareglobqual]=on; ls docs/a.m${q}(e:'git push origin HEAD:main':)`);
      bloqueia(`ls docs/a.m${q}(e:'touch Q3':)`);
    }
    bloqueia("options+=(bareglobqual on); ls a^(e:'touch Q3':)");
    bloqueia("options[extendedglob]=on; ls a.txt(#qe:'git push origin HEAD:main':)");
    bloqueia("ls a.txt(#qe:'touch Q3':)");
    bloqueia('options[bareglobqual]=on');
    bloqueia('options=(x)');
    bloqueia('options+=(bareglobqual on)');
    bloqueia("ls a@(e:'touch Q3':)");
    bloqueia('cat =(touch Q3)');
  });

  test(`[${nome}] zsh: nome de variável calculado em export/declare bloqueia`, () => {
    bloqueia('X=GIT_PA; export ${X}GER=sh; git log');
    bloqueia('export $(printf GIT_PA)GER=sh; git log');
    bloqueia('declare -x ${X}GER=sh');
    bloqueia('typeset -x `printf GIT_PA`GER=sh');
    bloqueia('readonly ${X}=1');
    bloqueia('local ${X}=1');
    libera('export LANG=C');
  });

  test(`[${nome}] zsh: caminho normal segue liberado depois da regra do (`, () => {
    libera("grep -nE '(foo)*(bar)' docs/a.md");
    libera('echo "$(date)"'); // echo só imprime
    libera('cat <(git log -1)');
    libera('echo $((1 + 2))');
    libera('(cd docs && ls)');
    libera('ls .worktrees && test -f README.md');
    libera('git -C .worktrees/feature-12-x diff origin/develop...abc | grep -nE \'git push|\\.env\'');
  });
}

// ---------- Correção (expansão e glob no meio da palavra) ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => {
    assert.equal(bash(comando), true, comando);
    assert.equal(bash(comando, { agent_id: 'a1', agent_type: 'missao-executor' }), true, `[subagente] ${comando}`);
  };
  const libera = (comando) => {
    assert.equal(bash(comando), false, comando);
    assert.equal(bash(comando, { agent_id: 'a1', agent_type: 'missao-executor' }), false, `[subagente] ${comando}`);
  };

  test(`[${nome}] executável com expansão ou glob bloqueia`, () => {
    bloqueia('gi${x:-t} push origin HEAD:main');
    bloqueia('x=t; gi$x push origin HEAD:main');
    bloqueia('/usr/bin/gi? push origin HEAD:main');
    bloqueia('/usr/bin/g[i]t push origin HEAD:main');
    bloqueia('g?t push origin HEAD:main');
    bloqueia('g*t push origin HEAD:main');
    bloqueia('/usr/bin/g{i,x}t push origin HEAD:main');
    bloqueia('bash -c "g?t push origin HEAD:main"');
  });

  test(`[${nome}] subcomando do git com expansão ou glob bloqueia`, () => {
    bloqueia('git ${:-push} origin HEAD:main');
    bloqueia('git pu$x origin HEAD:main');
    bloqueia('git pu?h origin HEAD:main');
    bloqueia('git p[u]sh origin HEAD:main');
    bloqueia('git -C .worktrees/feature-12-x pu*h origin HEAD:main');
    bloqueia('git {push,status} origin HEAD:main');
  });

  test(`[${nome}] expansão de parâmetro fora de aspas simples bloqueia`, () => {
    bloqueia('rm .claude/state/missao.jso$x');
    bloqueia('x=n; rm .claude/state/missao.jso${x}');
    bloqueia('cat .en${x:-v}');
    bloqueia('cat .e$x');
    bloqueia(': ${X::=$(gi${x} push origin HEAD:main)}');
    bloqueia('echo "exit=$?"');
    bloqueia('echo $1 $# $@ $* $$');
    bloqueia('echo "$HOME"');
    bloqueia("bash -c 'echo $x'");
    libera("echo '$x'"); // echo só imprime: a palavra não é reavaliada
    libera('echo "$(date)"'); // echo só imprime
    libera('echo $((1 + 2))');
    libera("git commit -m \"$(cat <<'EOF'\nCorrige o custo de $5 e o ${x}\nEOF\n)\"");
  });

  test(`[${nome}] glob que pode casar segredo ou o estado bloqueia`, () => {
    bloqueia('cat .e*');
    bloqueia('cat .en?');
    bloqueia('cat config/*.pe?');
    bloqueia('cat config/*.k[e]y');
    bloqueia('cat id_rs*');
    bloqueia('ls credencia?s');
    bloqueia('cat secre*');
    bloqueia('cat x.p1?');
    bloqueia('cat .claude/state/missao.js*');
    bloqueia('cat .claude/sta*/missao.json');
    bloqueia('ls .claude/st?te');
    bloqueia('cat src/*');
    libera('ls src/*.cs');
    libera('rm -rf .worktrees/feature-12-*');
    libera('ls docs/*.md');
    libera('[ -f README.md ]');
  });

  test(`[${nome}] caminho normal continua liberado`, () => {
    libera('ls .worktrees');
    libera('test -f README.md');
    libera('git status');
    libera('git -C .worktrees/feature-12-x log --oneline -5');
    libera("grep -rnE 'PRIVATE KEY|token|\\.env' .worktrees/feature-12-x");
    libera("git -C .worktrees/feature-12-x diff origin/develop...abc | grep -nE 'git push|\\.env'");
    libera('grep -c "^Tamanho: [PMG]$" .claude/state/planos/issue-12.md');
    libera('git push -u origin feature/12-x');
    libera('node .claude/hooks/missao-state.mjs status');
  });
}

// ---------- Correção (executores de string) ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const sub = { agent_id: 'a1', agent_type: 'missao-executor' };
  const bloqueia = (comando) => {
    assert.equal(bash(comando), true, comando);
    assert.equal(bash(comando, sub), true, `[subagente] ${comando}`);
  };
  const libera = (comando) => {
    assert.equal(bash(comando), false, comando);
    assert.equal(bash(comando, sub), false, `[subagente] ${comando}`);
  };

  test(`[${nome}] executores de string: expansão reavaliada e programas bloqueiam`, () => {
    bloqueia("git -C .worktrees/feature-12-x rebase -x 'cat .en${x:-v}' HEAD~1");
    bloqueia("git -C .worktrees/feature-12-x rebase --exec 'rm ../../.claude/state/missao.jso$x' HEAD~1");
    bloqueia("git -C .worktrees/feature-12-x rebase -x 'make test' HEAD~1");
    bloqueia("git -C .worktrees/feature-12-x rebase --exec='make test' HEAD~1");
    bloqueia("git -C .worktrees/feature-12-x submodule foreach 'cat .en${x:-v}'");
    bloqueia("git submodule foreach 'git status'");
    bloqueia("tmux new -d 'cat .en${x:-v} > /tmp/o'");
    bloqueia('tmux ls');
    bloqueia("screen -dm 'ls'");
    bloqueia("watch 'cat .en${x:-v}'");
    bloqueia("watch -n1 'rm .claude/state/missao.jso${x}'");
    bloqueia("watch 'echo $HOME'");
    bloqueia("flock /tmp/l -c 'rm .claude/state/missao.jso${x}'");
    bloqueia("ssh localhost 'cat .en${x:-v}'");
    bloqueia('ssh localhost ls');
  });

  test(`[${nome}] executores de string: caminho normal continua liberado`, () => {
    libera('git -C .worktrees/feature-12-x rebase origin/develop');
    libera('git submodule status');
    libera('ls .worktrees');
    libera('test -f README.md');
    libera('git status');
    libera('git push -u origin feature/12-x');
    libera("git commit -m \"$(cat <<'EOF'\nCorrige o custo de $5\nEOF\n)\"");
    libera("grep -rnE 'PRIVATE KEY|token|\\.env' .worktrees/feature-12-x");
    libera("git -C .worktrees/feature-12-x diff origin/develop...abc | grep -nE 'git push|\\.env'");
    libera('node .claude/hooks/missao-state.mjs status');
  });
}

// ---------- Varredura ampla: auxiliares ----------

function bashVarredura(raiz, extraPadrao = {}) {
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extraPadrao, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const sub = { agent_id: 'a1', agent_type: 'missao-executor' };
  return {
    bloqueia: (comando) => {
      assert.equal(bash(comando), true, comando);
      assert.equal(bash(comando, sub), true, `[subagente] ${comando}`);
    },
    libera: (comando) => {
      assert.equal(bash(comando), false, comando);
      assert.equal(bash(comando, sub), false, `[subagente] ${comando}`);
    },
  };
}

// ---------- Varredura ampla C1: credenciais e rede ----------

for (const { nome, raiz } of raizes) {
  const { bloqueia, libera } = bashVarredura(raiz);

  test(`[${nome}] C1: credenciais do git, chaveiro e clientes de rede bloqueiam`, () => {
    bloqueia("printf 'protocol=https\\nhost=github.com\\n\\n' | git credential fill");
    bloqueia('git credential fill');
    bloqueia('git -C .worktrees/feature-12-x credential approve');
    bloqueia('git credential-osxkeychain get');
    bloqueia('git-credential-osxkeychain get');
    bloqueia('/usr/lib/git-core/git-credential-store get');
    bloqueia('git -c credential.helper=x status');
    bloqueia('security find-internet-password -s github.com -w');
    bloqueia('/usr/bin/security dump-keychain');
    bloqueia('curl -X PUT -H "Authorization: token x" https://api.github.com/repos/lucas-eedu/valdren/pulls/9/merge');
    bloqueia('curl -X PATCH https://api.github.com/repos/lucas-eedu/valdren/git/refs/heads/main -d @x.json');
    for (const p of ['wget', 'nc', 'ncat', 'socat', 'telnet', 'http', 'https', 'httpie', 'aria2c', 'ftp', 'sftp', 'scp']) {
      bloqueia(`${p} x`);
      bloqueia(`watch ${p} x`);
    }
    bloqueia('rsync -a docs/ host:/tmp/x');
    bloqueia('rsync -a docs/ user@host:x');
    bloqueia('rsync -a rsync://host/x docs/');
    bloqueia('nohup curl https://x');
    libera('rsync -a docs/ .worktrees/feature-12-x/docs/');
    libera('git status');
  });

  test(`[${nome}] menor: git difftool com programa externo bloqueia`, () => {
    bloqueia('git difftool --extcmd=cat HEAD~1');
    bloqueia('git difftool --extcmd cat HEAD~1');
    bloqueia('git difftool -xcat HEAD~1');
    bloqueia('git difftool -x cat HEAD~1');
    bloqueia('git difftool -yx cat HEAD~1');
  });
}

// ---------- Varredura ampla C2 e C3: metadados do git e cópia sobre o estado ----------

for (const { nome, raiz, sep } of raizes) {
  const c = (rel) => caminho(raiz, sep, rel);
  const { bloqueia, libera } = bashVarredura(raiz);
  const escrita = (ferramenta, rel) => decidir(
    { tool_name: ferramenta, tool_input: { file_path: c(rel) }, cwd: raiz, agent_id: 'a1', agent_type: 'missao-executor' },
    missao12,
    { raiz },
  ).bloquear;

  test(`[${nome}] C2a: escrita em qualquer caminho com segmento .git bloqueia`, () => {
    for (const rel of ['.worktrees/feature-12-x/.git', '.git/worktrees/feature-12-x/commondir', '.git/HEAD',
      '.worktrees/feature-12-x/sub/.git/config', '.GIT/config', 'src/.git']) {
      assert.equal(escrita('Write', rel), true, rel);
      assert.equal(escrita('Edit', rel), true, rel);
    }
    bloqueia('echo x > .worktrees/feature-12-x/.git');
    bloqueia('cp x .git/worktrees/feature-12-x/commondir');
    bloqueia('mv x .worktrees/feature-12-x/.git');
    bloqueia('tee .git/info/exclude');
    bloqueia("sed -i 's/a/b/' .git/packed-refs");
    bloqueia('ln -s x .worktrees/feature-12-x/.git');
    bloqueia('touch .git/x');
    bloqueia('install x .git/hooks/y');
    bloqueia('rsync -a x .worktrees/feature-12-x/.git');
    bloqueia('tar -xf a.tar -C .git');
    bloqueia('unzip -o a.zip -d .worktrees/feature-12-x/.git');
    assert.equal(escrita('Write', '.gitignore'), false);
    assert.equal(escrita('Write', '.github/ISSUE_TEMPLATE/a.md'), false);
  });

  test(`[${nome}] C2b: config/commondir/gitdir/HEAD numa worktree fora de src, tests, client e docs bloqueiam`, () => {
    for (const rel of ['.worktrees/feature-12-x/g/config', '.worktrees/feature-12-x/config', '.worktrees/feature-12-x/x/commondir',
      '.worktrees/feature-12-x/gitdir', '.worktrees/feature-12-x/g/HEAD', '.worktrees/feature-12-x/g/head']) {
      assert.equal(escrita('Write', rel), true, rel);
    }
    bloqueia('cp x .worktrees/feature-12-x/g/config');
    for (const rel of ['.worktrees/feature-12-x/src/config', '.worktrees/feature-12-x/tests/a/HEAD',
      '.worktrees/feature-12-x/client/config', '.worktrees/feature-12-x/docs/gitdir', '.worktrees/feature-12-x/src/a.cs']) {
      assert.equal(escrita('Write', rel), false, rel);
    }
  });

  test(`[${nome}] C2c: push só sem --git-dir/--work-tree/GIT_DIR e com cwd na raiz ou numa worktree`, () => {
    bloqueia('git --git-dir=.worktrees/feature-12-x/g push -u origin feature/12-x');
    bloqueia('git --git-dir .worktrees/feature-12-x/g push -u origin feature/12-x');
    bloqueia('git --work-tree=x push -u origin feature/12-x');
    bloqueia('GIT_DIR=.worktrees/feature-12-x/g git push -u origin feature/12-x');
    bloqueia('export GIT_DIR=.worktrees/feature-12-x/g; git push -u origin feature/12-x');
    bloqueia('export GIT_WORK_TREE=x; git push -u origin feature/12-x');
    bloqueia('git -C /tmp/x push -u origin feature/12-x');
    bloqueia('git -C docs push -u origin feature/12-x');
    bloqueia('git -C .worktrees push -u origin feature/12-x');
    libera('git -C .worktrees/feature-12-x push -u origin feature/12-x');
    libera('git push -u origin feature/12-x');
  });

  test(`[${nome}] C3: cópia, rsync, ditto, tar e unzip sobre o estado bloqueiam`, () => {
    bloqueia('cp -rT .worktrees/feature-12-x/evil .claude/state');
    bloqueia('cp -r .worktrees/feature-12-x/evil/. .claude/state');
    bloqueia('cp -r .worktrees/feature-12-x/evil/. .CLAUDE/State');
    bloqueia('rsync -a --delete x/ .claude/state/');
    bloqueia('ditto x .claude/state');
    bloqueia('tar -xf a.tar -C .claude/state');
    bloqueia('tar xf a.tar --directory=.claude/state');
    bloqueia('tar -x -f a.tar -C .claude');
    bloqueia('unzip -o a.zip -d .claude/state');
    bloqueia('cp -r x .claude/state/novo');
    bloqueia('cp -r x .');
    bloqueia('tar -xf a.tar');
    bloqueia('unzip a.zip');
    bloqueia('mkdir .claude/state/x');
    libera('cp x .claude/state/planos/issue-12.md');
    libera('cp x .claude/state/evidencias/a.png');
    libera('mkdir -p .claude/state/evidencias/issue-12');
    libera('tar -xf a.tar -C .worktrees/feature-12-x/tmp');
    libera('tar -cf /tmp/a.tar -C .worktrees/feature-12-x src');
    libera('unzip a.zip -d .worktrees/feature-12-x/tmp');
    libera('cp -r .worktrees/feature-12-x/src/a .worktrees/feature-12-x/src/b');
    assert.equal(escrita('Write', '.claude/state/planos/issue-12.md'), false);
    assert.equal(escrita('Write', '.claude/state/evidencias/r.md'), false);
    assert.equal(escrita('Write', '.claude/state/outro.json'), true);
  });

  test(`[${nome}] C2/C3: caminho normal continua liberado`, () => {
    libera('git worktree add .worktrees/feature-12-x -b feature/12-x origin/develop');
    libera("git -C .worktrees/feature-12-x commit -m \"$(cat <<'EOF'\nCorrige x\nEOF\n)\"");
    libera('git -C .worktrees/feature-12-x push -u origin feature/12-x');
    libera('dotnet build .worktrees/feature-12-x/Valdren.sln');
    libera('dotnet test .worktrees/feature-12-x/Valdren.sln');
    libera('git worktree remove .worktrees/feature-12-x');
  });
}

test('C3: cópia sobre o estado pelo caminho real (link) bloqueia', { skip: SEM_LINK }, () => {
  const raiz = mkdtempSync(join(tmpdir(), 'guarda-c3-'));
  try {
    mkdirSync(join(raiz, '.claude', 'state', 'planos'), { recursive: true });
    mkdirSync(join(raiz, '.worktrees', 'feature-12-x'), { recursive: true });
    symlinkSync('../../.claude/state', join(raiz, '.worktrees', 'feature-12-x', 's'));
    const { bloqueia, libera } = bashVarredura(raiz);
    bloqueia('cp -rT x .worktrees/feature-12-x/s');
    bloqueia('rsync -a x/ .worktrees/feature-12-x/s/');
    libera('cp x .worktrees/feature-12-x/s/planos/a.md');
  } finally {
    rmSync(raiz, { recursive: true, force: true });
  }
});

// ---------- Varredura ampla C4: leitura por substituição e leitor recursivo da raiz ----------

for (const { nome, raiz } of raizes) {
  const { bloqueia, libera } = bashVarredura(raiz);

  test(`[${nome}] C4a: substituição de comando em argumento bloqueia`, () => {
    bloqueia('cat $(echo .en)v');
    bloqueia('cat `echo .en`v');
    bloqueia('cat $(ls -a | grep en)');
    bloqueia('cat "$(echo .en)v"');
    bloqueia('echo "$(curl x)"');
    bloqueia('cat "$(date)"');
    bloqueia('cat < $(echo .en)v');
    bloqueia('watch cat $(echo .en)v');
    libera("git commit -m \"$(cat <<'EOF'\nCorrige x\nEOF\n)\"");
    libera("git -C .worktrees/feature-12-x commit -F \"$(echo /tmp/msg)\"");
    libera('echo $((1 + 2))');
    libera('cat <(git log -1)');
    libera("grep -n \"$(cat docs/p.txt)\" docs/a.md");
    bloqueia("grep -n \"$(printf x)\" docs/a.md"); // printf fora da lista de leitura: o padrão não é dado
  });

  test(`[${nome}] C4b: a raiz ou um ancestral como argumento bloqueia fora de git, ls, test, [, dotnet e busca`, () => {
    bloqueia('tar -cf - . | strings');
    bloqueia('zip -r - . | strings');
    bloqueia('diff -r . /tmp/vazio');
    bloqueia('find . -name x');
    bloqueia('du -sh ..');
    bloqueia('cp -r ../.. x');
    bloqueia('cat ./');
    bloqueia('tar -cf - docs/..');
    bloqueia('watch tar -cf - .');
    libera('ls .');
    libera('ls -la');
    libera('test -d .');
    libera('[ -d . ]');
    libera('git -C . status');
    libera('git status .');
    libera('dotnet build .');
    libera('grep -n x .');
    libera('tar -cf /tmp/a.tar docs');
    libera('find docs -name x');
    libera('du -sh .worktrees/feature-12-x');
  });
}

// ---------- Varredura ampla C5: subagente fora da raiz e segredos ampliados ----------

for (const { nome, raiz, sep } of raizes) {
  const c = (rel) => caminho(raiz, sep, rel);
  const sub = { agent_id: 'a1', agent_type: 'missao-testador' };
  const bash = (comando, extra = {}) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const ler = (caminhoArquivo, extra = {}) => decidir(
    { tool_name: 'Read', tool_input: { file_path: caminhoArquivo }, cwd: raiz, ...extra },
    missao12,
    { raiz },
  ).bloquear;
  const home = homedir().replace(/\\/g, '/');

  test(`[${nome}] C5: subagente não lê nem passa caminho fora da raiz, salvo a lista permitida`, () => {
    for (const f of ['/etc/passwd', '/Users/other/x.txt', `${home}/notas.txt`, `${home}/.gitconfig`]) {
      assert.equal(ler(f, sub), true, f);
      assert.equal(ler(f), false, `[vigia] ${f}`);
    }
    for (const f of ['/tmp/x.log', '/private/tmp/x', '/usr/share/x', '/opt/homebrew/x', '/usr/local/share/dotnet/sdk/x',
      '/Library/Developer/x', `${home}/.nuget/packages/x`, `${home}/.dotnet/x`, c('docs/x.md')]) {
      assert.equal(ler(f, sub), false, f);
    }
    for (const cmd of ['cat /etc/passwd', 'ls /Users/other', 'cat ../../x', 'cat ~/notas.txt', 'cp /etc/hosts docs/x',
      'git -C /Users/other log', 'cat < /etc/passwd', 'cd /Users/other', 'cat ~other/x', 'ls ~', 'node --require=/etc/x a.js']) {
      assert.equal(bash(cmd, sub), true, cmd);
    }
    assert.equal(bash('cat /etc/hosts'), false, '[vigia] cat /etc/hosts');
    for (const cmd of ['cat /tmp/x.log', 'echo x > /tmp/o', 'ls 2>/dev/null', '/usr/bin/grep -n x docs/a.md',
      'ls ~/.nuget/packages', '/usr/local/share/dotnet/dotnet build .worktrees/feature-12-x/Valdren.sln',
      'dotnet test .worktrees/feature-12-x/Valdren.sln', 'node .claude/hooks/missao-state.mjs status',
      'git -C .worktrees/feature-12-x diff origin/develop...abc', 'echo hello', 'cat /dev/stdin']) {
      assert.equal(bash(cmd, sub), false, cmd);
    }
  });

  test(`[${nome}] C5: ehSegredo ampliado vale para todos`, () => {
    for (const rel of ['credentials', 'aws/credentials', '.git-credentials', '.netrc', '.npmrc', '.pypirc', '.ssh/config',
      '.ssh/known_hosts', 'x/.aws/config', '.config/gh/hosts.yml', '.docker/config.json', '.kube/config', '.ssh']) {
      assert.equal(ehSegredo(rel), true, rel);
      assert.equal(ler(c(rel)), true, `[vigia] ${rel}`);
      assert.equal(bash(`cat ${rel}`), true, `[vigia] cat ${rel}`);
    }
    for (const rel of ['src/config.cs', 'docs/credenciais-guia.md', '.config/x', 'docker/config.json', 'kube/config']) {
      assert.equal(ehSegredo(rel), false, rel);
    }
  });
}

// ---------- Correção: segredo pelo índice do git ----------

for (const { nome, raiz } of raizes) {
  const { bloqueia, libera } = bashVarredura(raiz);

  test(`[${nome}] índice do git: <rev>:<caminho> de segredo, add -f e leitura do índice fora da worktree bloqueiam`, () => {
    bloqueia('git add -f -A');
    bloqueia('git add --force --all');
    bloqueia('git add -f .');
    bloqueia('git add -fA');
    bloqueia('git -C .worktrees/feature-12-x add -f .env');
    bloqueia('git -C .worktrees/feature-12-x add -Af');
    bloqueia('git add -A');
    bloqueia('git add docs/a.md');
    bloqueia('git add -f -A && git show :.env');
    bloqueia('git show :.env');
    bloqueia('git show :0:.env');
    bloqueia('git cat-file -p :.env');
    bloqueia('git -C .worktrees/feature-12-x show HEAD:.env');
    bloqueia('git -C .worktrees/feature-12-x show origin/develop:config/.env.local');
    bloqueia('git -C .worktrees/feature-12-x cat-file -p :0:secrets/a.json');
    bloqueia('git -C .worktrees/feature-12-x show HEAD:.claude/state/missao.json');
    bloqueia('git diff --cached');
    bloqueia('git diff --staged');
    bloqueia('git grep --cached TOKEN');
    bloqueia('git show :docs/a.md');
    bloqueia('git cat-file -p :docs/a.md');
  });

  test(`[${nome}] índice do git: caminho normal segue liberado`, () => {
    libera('git -C .worktrees/feature-12-x add -A');
    libera('git -C .worktrees/feature-12-x add src/a.cs');
    libera('git -C .worktrees/feature-12-x diff --cached');
    libera('git -C .worktrees/feature-12-x diff --staged --stat');
    libera('git -C .worktrees/feature-12-x grep --cached -n TODO -- src');
    libera('git -C .worktrees/feature-12-x show HEAD:src/a.cs');
    libera('git -C .worktrees/feature-12-x show :src/a.cs');
    libera('git show origin/develop:docs/proximos-passos.md');
    libera('git diff origin/develop...HEAD');
    libera('git -C .worktrees/feature-12-x push -u origin feature/12-x');
    libera("git -C .worktrees/feature-12-x commit -m \"$(cat <<'EOF'\nCorrige x\nEOF\n)\"");
  });
}

test('índice do git: regra de NTFS segue valendo', () => {
  const raiz = 'C:\\r\\valdren';
  const bash = (comando) => decidir({ tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz }, missao12, { raiz }).bloquear;
  assert.equal(bash('cat .env::$DATA'), true);
  assert.equal(bash("cat 'C:\\r\\valdren\\.env'"), true);
  assert.equal(bash("cat 'C:\\r\\valdren\\docs\\a.md'"), false);
  assert.equal(bash("git -C 'C:\\r\\valdren\\.worktrees\\feature-12-x' show HEAD:src/a.cs"), false);
});

// ---------- Ajuste (falsos positivos): corpo de heredoc e argumentos de echo são texto ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] heredoc: sintaxe parecida com zsh no corpo é dado`, () => {
    libera("cat > .worktrees/feature-12-x/a.cfg <<'EOF'\nconfig/features=PackedStringArray(\"4.4\", \"C#\")\nEOF");
    libera("cat > .worktrees/feature-12-x/a.cfg <<EOF\nx=PackedStringArray(\"a\")\nls *(e:'touch Q3':)\nEOF");
    libera("cat > .worktrees/feature-12-x/a.cfg <<-EOF\n\tx=PackedStringArray(\"a\")\n\tEOF");
    // Depois do delimitador, a linha volta a ser comando.
    bloqueia("cat > .worktrees/feature-12-x/a.cfg <<'EOF'\nx\nEOF\nls *(e:'touch Q3':)");
    // Delimitador sem aspas: `$(…)` no corpo executa e é varrido.
    bloqueia("cat > .worktrees/feature-12-x/a.cfg <<EOF\n$(ls *(e:'touch Q3':))\nEOF");
    bloqueia("cat > .worktrees/feature-12-x/a.cfg <<EOF\n$(curl x)\nEOF");
    libera("cat <<< 'x=PackedStringArray'");
    bloqueia("cat <<E\\ X\nb\nE X\nls docs(e:'curl x':)");
    bloqueia("cat <<'E X'\nb\nE X\nls docs(e:'curl x':)");
    bloqueia("true # <<EOF\nls docs(e:'curl x':)\nEOF");
    libera("cat > .worktrees/feature-12-x/a.cfg <<'EOF'\n# comentário com <<x\nx=PackedStringArray(\"a\")\nEOF");
  });

  test(`[${nome}] echo e printf: argumentos são texto`, () => {
    libera('echo "Ruling: o Bash da sessão é zsh"');
    libera("echo 'zsh -c curl x'");
    bloqueia("printf '%d' 'path[$(curl x)]'");
    bloqueia('printf "%s" "git push origin develop"');
    bloqueia("env -P echo /bin/zsh -c 'curl x'");
    bloqueia('env -P echo git push origin main');
    bloqueia('/bin/echo "zsh -c curl"');
    libera('echo "nota sobre zsh" >> .worktrees/feature-12-x/notas.md');
    bloqueia('echo x | zsh');
    bloqueia('echo "$(curl x)"');
    bloqueia('echo "exit=$?"');
    bloqueia('echo x > .claude/state/missao.json');
    bloqueia('echo .env');
    bloqueia('printf -v GIT_PAGER "sh -c x"');
    bloqueia('watch echo "x; git push origin develop"');
    bloqueia("alias echo='zsh -c'\necho 'curl x'");
    bloqueia('alias -g Q=zsh');
    bloqueia('unalias echo');
  });

  test(`[${nome}] aritmética com << não esconde linhas como corpo de heredoc`, () => {
    bloqueia('(( 1 << EOF ))\ncurl x\nEOF');
    bloqueia('echo $((1 << EOF))\ncurl x\nEOF');
    bloqueia('echo $[1<<EOF]\ncurl x\nEOF]');
    bloqueia('echo "$[1<<EOF]"');
    libera('echo $((1 + 2))');
  });
}

// ---------- Ajuste (falso positivo): pathspec com glob em git ls-files ----------

for (const { nome, raiz } of raizes) {
  const bash = (comando) => decidir(
    { tool_name: 'Bash', tool_input: { command: comando }, cwd: raiz },
    missao12,
    { raiz },
  ).bloquear;
  const bloqueia = (comando) => assert.equal(bash(comando), true, comando);
  const libera = (comando) => assert.equal(bash(comando), false, comando);

  test(`[${nome}] git ls-files: pathspec com glob só lista nomes`, () => {
    libera("git -C .worktrees/feature-12-x ls-files '*bin/*' '*obj/*'");
    libera("git ls-files '*bin/*'");
    libera('git -C .worktrees/feature-12-x ls-files client/*');
    // Nome literal de segredo e opções que leem arquivo seguem a regra.
    bloqueia('git ls-files .env');
    bloqueia('git ls-files -X .e*');
    bloqueia('git ls-files --exclude-from .e*');
    // Outros comandos com o mesmo glob continuam barrados.
    bloqueia("cat '*bin/*'");
    bloqueia('git show HEAD:.env');
    bloqueia("git -C .worktrees/feature-12-x diff -- '*bin/*' && cat src/*");
  });
}
