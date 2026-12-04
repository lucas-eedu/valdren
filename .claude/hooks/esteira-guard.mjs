// Guarda da esteira: hook PreToolUse. Lê o evento no stdin; código 2 bloqueia, 0 libera.
// Fora de missão libera tudo. Com missão ativa, erro interno bloqueia (falha fechada).
import * as fs from 'node:fs';
import { existsSync, readFileSync, realpathSync } from 'node:fs';
import { homedir } from 'node:os';
import { posix } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ler, arquivoEstado } from './missao-state.mjs';

// Riscos residuais conhecidos (aceitos nesta versão):
// - O hook que não chega a rodar (node ausente, erro de import, arquivo apagado) sai com código ≠ 2:
//   falha aberta. A fumaça `gh --version` da ativação da missão confere que a guarda está de pé.
// - O vigia (sessão principal) tem outros servidores MCP liberados (Gmail, Supabase, Drive...); os
//   subagentes da esteira não os têm (limitados pelo `tools:` de cada agente).
// - Subagente sem `agent_type` no evento: a regra "subagente da esteira sem missão válida bloqueia tudo"
//   não se aplica; se o estado sumir ou expirar no meio da missão, esse subagente fica sem barreira.
// - Links simbólicos: Write/Edit resolvem o pai existente mais próximo (realpath) e reaplicam as regras;
//   o Bash analisa o texto (só `ln` é barrado para .claude/, .git/ e fora da raiz), sem resolver links.
// - Caminhos comparados sem diferenciar maiúsculas só para o estado da missão, .claude/ e .github/workflows/;
//   "dentro da raiz" diferencia maiúsculas fora do Windows.
// - Grep sem filtro sobre a raiz pode alcançar `.env` se a busca incluir arquivos ocultos; o `pattern`
//   do Grep é regex de conteúdo e não é verificado (só `path` e `glob`).
// - `?` e classes de caracteres em globs (`*.?em`, `.?nv*`, `.e[a-z]v`) ainda contornam o filtro do Grep.
// - Busca no Bash (`grep`, `egrep`, `fgrep`, `rg`, `ugrep`, `git grep`) executada diretamente: o padrão é dado
//   (não passa pela regra de segredo nem é reavaliado como comando); os caminhos precisam estar dentro da
//   raiz, fora de segredo. Busca recursiva (`-r`/`-R`, `rg`, `ugrep`, `git grep --untracked/--no-index`) na
//   raiz ou acima dela bloqueia; numa subpasta (`.worktrees/<x>/`, `docs/`, `src/`, `.claude/state/`...)
//   libera e ainda pode alcançar um `.env` que esteja dentro dela (risco aceito, como no Grep).
// - Na busca, opções que recebem valor são reconhecidas só pelas listas da guarda; uma opção com valor
//   desconhecida faz o valor virar o padrão e o padrão virar caminho (falha fechada). Opções que executam
//   programas (`rg --pre`, `git grep -O`, `ugrep --filter/--pager/--view`) bloqueiam; configuração já
//   gravada (`RIPGREP_CONFIG_PATH` ou `GREP_OPTIONS` já exportados no ambiente, `core.pager` do git) não é vista;
//   qualquer palavra com `GREP_OPTIONS` bloqueia. O padrão só é dado quando o comando inteiro usa apenas
//   executáveis de leitura (busca, `git grep/diff/log/show/status/rev-parse/ls-files`, `cat`, `head`, `tail`,
//   `wc`, `sort`, `uniq`, `cut`, `tr`, `test`, `[`, `true`), sem atribuições nem controle do shell.
// - O `grep` da sessão do Claude Code é uma função do shell que roda o ugrep com `--hidden`: a busca recursiva
//   numa subpasta encontra arquivos ocultos, como `.env`, também no `grep` comum (a guarda vê o texto `grep`).
// Bash (análise estática do texto do comando; o shell real pode divergir):
// - Aliases e configuração já gravados no `.gitconfig` ou no `.git/config` (ex.: `alias.p`, `remote.origin.push`)
//   antes da missão: `git p` ou `git push origin <branch>` podem ir para outro destino.
// - Execução via scripts em arquivo (`bash x.sh`, `source`, `make`, `npm run`) e interpretadores com `-e`/`-c`
//   (`node -e`, `python -c`, `perl -e`, `ruby -e`, `osascript -e`): o conteúdo não é analisado; interpretadores
//   também abrem rede (`python3 -m http.server`, `urllib`) sem passar pela lista de clientes de rede.
// - O build roda código do diff antes da revisão de segurança `diff`: `dotnet build`/`dotnet test` executam
//   alvos do MSBuild (`Exec`, `Directory.Build.props/targets`) e geradores do próprio branch.
// - Clientes de rede (`curl`, `wget`, `nc`, `socat`, `scp`, `rsync host:`...), `security`, `git credential*`,
//   `tmux`, `screen` e `ssh` bloqueiam em qualquer posição; programas de rede fora da lista, não.
// - Escrita: segmento `.git` em qualquer lugar e `config`/`commondir`/`gitdir`/`HEAD` numa worktree (fora de
//   src/, tests/, client/, docs/) bloqueiam; `.claude/state` (ela, ancestrais e o que não é planos/ ou
//   evidencias/) bloqueia como destino, também pelo caminho real. Programas de escrita fora de
//   `alvosDeEscrita` (`patch`, `git apply`, editores...) continuam sem destino verificado.
// - Leitura: substituição de comando em argumento bloqueia (salvo a mensagem do git, o padrão de busca e
//   heredoc); a raiz ou um ancestral como argumento só para git, ls, test, [, dotnet, cd e busca. Subagente
//   `missao-*` não lê nem passa caminho fora da raiz, salvo /tmp, /dev/*, /usr, /bin, /opt/homebrew, o .NET
//   e ~/.nuget; o vigia sim.
//   (`bash -c`, `sh -c`, `eval` e `env -S` são analisados; shell lendo da entrada padrão bloqueia.)
// - `remote.origin.push` (ou `url.*.pushInsteadOf`) já configurado antes da missão: o push na forma
//   permitida `git push origin <branch>` usa esse mapeamento e pode atualizar outro ref.
// - `xargs` e `find -exec`: o comando é analisado, mas os argumentos vindos da entrada só existem em tempo de execução.
// - Expansão de parâmetro fora de aspas simples (`$x`, `${…}`, `$1`, `$?`...) falha fechada em qualquer nível
//   no comando e em toda palavra reavaliada (é o texto que um shell interno expande; `awk '{print $1}'`
//   bloqueia, falso positivo aceito);
//   executável ou subcomando do git com `$`, crase, glob ou chaves bloqueia; glob que possa casar nome de
//   segredo, o estado da missão ou `.claude/state` bloqueia (`cat src/*` bloqueia, `ls src/*.cs` passa), salvo o
//   pathspec de `git ls-files`, que só lista nomes (`git ls-files '*bin/*'` passa; `-X`/`--exclude-from` não).
//   Executores de string: `bash/sh/zsh -c`, `eval`, `env -S`, `xargs`, `find -exec` são analisados; `watch`,
//   `flock -c`, `setsid`, `nohup`, `timeout`... só pela reavaliação genérica de palavras; `git rebase -x/--exec`,
//   `git submodule foreach`, `tmux`, `screen` e `ssh` bloqueiam. Não modelados: `=git` do zsh (expansão
//   `equals`, ligada por padrão; com `noequals` vira texto) e outros programas que executam strings.
//   Continua sem verificação: `~` de outro usuário; glob sem ponto não é testado contra extensões
//   (`conf*` pode casar `conf.pem`; `rm -rf .worktrees/feature-12-*` passa).
// - Falhas fechadas aceitas (falsos positivos conhecidos): executável começando com `$` bloqueia
//   (ex.: `"$HOME/.dotnet/dotnet" build`); toda palavra com espaço ou metacaractere de shell é
//   reavaliada como comando (ex.: `watch grep "git push" docs` bloqueia), salvo a mensagem
//   de commit (`-m`/`--message`/`-F`/`--file`) quando o executável é o próprio git, o padrão de uma busca
//   executada diretamente (`grep "git push" docs` libera) e os argumentos de `echo` literal como primeira
//   palavra, que só imprime (`echo "rm -rf src"` libera; a regra de segredo segue valendo; `printf` não,
//   porque o `%d` do zsh avalia aritmética);
//   nome de shell em qualquer posição sem script bloqueia (ex.: `which bash`).
// - O Bash da sessão é zsh: qualificadores de glob (`*(e:…:)`, `*(#qe:…:)`) e `=(…)` executam código; a guarda
//   falha fechada em `(` colado a qualquer caractere que não seja espaço nem operador fora de aspas (só `$(`,
//   `<(` e `>(` passam) e bloqueia `setopt`, `unsetopt`, `emulate`, `zmodload`, `alias`, `unalias`, `set -o/+o` e o array `options`. Corpo de heredoc fica fora dessa varredura (é dado; com delimitador sem aspas e `$(`/crase, é
//   varrido; delimitador com aspas desbalanceadas ou `\` no fim bloqueia; `<<` em comentário não abre heredoc).
//   `((…))`/`$((…))`/`$[…]` junto com `<<` bloqueia (deslocamento, não heredoc).
//   Outras expansões próprias do zsh não são modeladas pelo analisador.
// - `cd` é tratado de forma conservadora (todos os diretórios possíveis valem); por isso
//   `cd .worktrees/x && git reset --hard` bloqueia: use `git -C <worktree>` ou o cwd da ferramenta.
// - Conteúdo de `.claude/` trazido por git de outra branch (checkout de branch, merge, rebase, plumbing).
// - Índice do git: `<rev>:<caminho>`/`:<n>:<caminho>` de segredo ou do estado bloqueia; `git add` só numa worktree e
//   nunca com -f; ler o índice (`diff --cached`, `grep --cached`, `show :…`) só numa worktree. Um `.env` já
//   rastreado num commit continua legível por `git show <rev>` sem caminho (diff do commit inteiro).
// - Escrita por programas não listados (`patch`, `git apply`, `cpio`, editores) não tem o destino verificado.
const PREFIXO = 'Bloqueado pela esteira: ';
const SUFIXO = 'Barreira da missão: não contorne nem desative; devolva `RESULTADO: bloqueado` citando esta mensagem.';

export const LIBERA = { bloquear: false };

export function bloqueio(motivo) {
  return { bloquear: true, motivo: `${PREFIXO}${motivo} ${SUFIXO}` };
}

// ---------- Caminhos ----------

const COM_UNIDADE = /^[a-z]:(\/|$)/;

// Absoluto, com "/", unidade em minúscula (c:/...), "." e ".." resolvidos.
// "/c/..." (Git Bash) vira "c:/..." quando o contexto é Windows (plataforma win32 ou cwd com unidade);
// em POSIX, "/r/valdren" continua sendo um caminho POSIX.
export function normalizarCaminho(caminho, cwd) {
  const comUnidade = (x) => /^[a-zA-Z]:([\\/]|$)/.test(String(x ?? ''));
  const contextoWindows = process.platform === 'win32' || comUnidade(cwd) || comUnidade(caminho);
  const bruto = (texto) => {
    let t = String(texto).replace(/\\/g, '/');
    if (contextoWindows) t = t.replace(/^\/([a-zA-Z])(?=\/|$)/, '$1:');
    return t.replace(/^([a-zA-Z]):/, (_, u) => `${u.toLowerCase()}:`);
  };
  let t = bruto(caminho);
  if (!COM_UNIDADE.test(t) && !t.startsWith('/')) {
    t = `${bruto(cwd ?? '/').replace(/\/+$/, '')}/${t}`;
  }
  let unidade = '';
  if (/^[a-z]:/.test(t)) {
    unidade = t.slice(0, 2);
    t = t.slice(2) || '/';
  }
  if (contextoWindows) {
    // O Windows ignora pontos/espaços finais de segmento e trata ":fluxo" (NTFS/ADS) como o mesmo arquivo.
    t = t.split('/').map((seg, i) => (seg === '.' || seg === '..' || (i === 0 && seg === '')
      ? seg
      : (seg.split(':')[0].replace(/[. ]+$/, '') || seg))).join('/');
  }
  t = posix.normalize(t.startsWith('/') ? t : `/${t}`);
  if (t.length > 1) t = t.replace(/\/+$/, '');
  return `${unidade}${t}`;
}

export function dentro(caminho, pasta) {
  let p = normalizarCaminho(pasta, '/');
  let a = normalizarCaminho(caminho, p);
  if (COM_UNIDADE.test(p) || COM_UNIDADE.test(a)) {
    a = a.toLowerCase();
    p = p.toLowerCase();
  }
  const prefixo = p.endsWith('/') ? p : `${p}/`;
  return a === p || a.startsWith(prefixo);
}

export function ehSegredo(caminho) {
  const bruto = String(caminho).replace(/\\/g, '/');
  const comUnidade = /^[a-zA-Z]:/.test(bruto);
  const partes = bruto.split('/').filter(Boolean)
    .map((p, i) => (comUnidade && i === 0 ? p : p.split(':')[0].replace(/[. ]+$/, '')));
  if (partes.length === 0) return false;
  // Nome curto 8.3 (ENV~1): em caminho do Windows, falha fechada.
  if (comUnidade && partes.some((p) => /~\d/.test(p))) return true;
  const nome = partes[partes.length - 1].toLowerCase();
  const pastas = partes.slice(0, -1).map((p) => p.toLowerCase());
  if (/^\.env([.*?[]|$)/.test(nome)) return true;
  if (/\.(pem|key|pfx|p12)$/.test(nome)) return true;
  if (nome === 'id_rsa' || nome === 'id_ed25519' || nome === 'id_ecdsa') return true;
  if (nome.startsWith('secrets')) return true;
  // Credenciais de ferramentas: git, netrc, npm, pypi, ssh, aws, gh, docker e kubernetes.
  if (nome === 'credentials' || nome.startsWith('credentials.')) return true;
  if (['.git-credentials', '.netrc', '.npmrc', '.pypirc'].includes(nome)) return true;
  const todas = [...pastas, nome];
  if (todas.some((p) => p === '.ssh' || p === '.aws')) return true;
  if (todas.some((p, i) => p === '.config' && todas[i + 1] === 'gh')) return true;
  if (pastas[pastas.length - 1] === '.docker' && nome === 'config.json') return true;
  if (pastas[pastas.length - 1] === '.kube' && nome === 'config') return true;
  return todas.some((p) => p === 'credenciais' || p === 'secrets');
}

export function ehProtegido(caminhoNormalizado) {
  const c = `${caminhoNormalizado.toLowerCase()}/`;
  if (COM_UNIDADE.test(c) && /\/[^/]*~\d/.test(c)) return true; // nome curto 8.3: falha fechada
  return /\/\.claude\/(?!state\/)/.test(c) || c.includes('/.github/workflows/');
}

// ---------- Decisão ----------

const FERRAMENTAS_ESCRITA = new Set(['Write', 'Edit', 'MultiEdit', 'NotebookEdit']);

function regrasEscrita(alvo, absoluto, ctx) {
  if (ehSegredo(alvo) || ehSegredo(absoluto)) return bloqueio(`a missão não grava em arquivos de segredo (${alvo}).`);
  if (!dentro(absoluto, ctx.raiz)) return bloqueio(`a missão não grava fora da raiz do repositório (${alvo}).`);
  if (ehProtegido(absoluto)) return bloqueio('a missão não altera .claude/ nem .github/workflows/.');
  if (arquivosEstado(ctx).some((e) => mesmoCaminho(absoluto, e))) return bloqueio(MOTIVO_VIGIA);
  if (caminhoProtegido(absoluto, 'destino', ctx)) return bloqueio(MOTIVO_PROTEGIDO);
  return null;
}

function decidirEscrita(entrada, evento, ctx) {
  const alvo = entrada.file_path ?? entrada.notebook_path;
  if (typeof alvo !== 'string' || alvo === '') return LIBERA;
  const absoluto = normalizarCaminho(alvo, evento.cwd ?? ctx.raiz);
  const r = regrasEscrita(alvo, absoluto, ctx);
  if (r) return r;
  // Links simbólicos: as regras valem também para o caminho real (pai existente mais próximo resolvido).
  const real = caminhoReal(absoluto);
  if (real === null) return bloqueio(`link simbólico quebrado ou em laço no caminho (${alvo}).`);
  if (real === absoluto) return LIBERA;
  const raiz = normalizarCaminho(ctx.raiz, '/');
  const raizReal = caminhoReal(raiz) ?? raiz;
  return regrasEscrita(alvo, real, { ...ctx, raiz: raizReal }) ?? LIBERA;
}

// Resolve com realpath o pai existente mais próximo (sem seguir o que ainda não existe).
// Devolve null para link quebrado ou em laço (falha fechada em quem chama).
export function caminhoReal(absoluto) {
  if (process.platform !== 'win32' && COM_UNIDADE.test(absoluto)) return absoluto;
  const pai = (b) => {
    const i = b.lastIndexOf('/');
    if (i <= 0) return '/';
    const p = b.slice(0, i);
    return /^[a-z]:$/i.test(p) ? `${p}/` : p;
  };
  const resto = [];
  let base = absoluto;
  for (;;) {
    let existe = false;
    try {
      fs.lstatSync(base);
      existe = true;
    } catch (e) {
      if (e.code !== 'ENOENT' && e.code !== 'ENOTDIR') throw e;
    }
    if (existe) break;
    const p = pai(base);
    if (p === base) return absoluto;
    resto.unshift(base.slice(base.lastIndexOf('/') + 1));
    base = p;
  }
  let real;
  try {
    real = realpathSync.native(base);
  } catch (e) {
    if (e.code === 'ENOENT' || e.code === 'ELOOP' || e.code === 'ENOTDIR') return null;
    throw e;
  }
  return normalizarCaminho([real.replace(/[\\/]+$/, ''), ...resto].join('/'), '/');
}

const MOTIVO_VIGIA = 'só o vigia controla a missão.';

// Sem diferenciar maiúsculas (APFS e NTFS não diferenciam): falha fechada.
function mesmoCaminho(a, b) {
  return normalizarCaminho(a, '/').toLowerCase() === normalizarCaminho(b, '/').toLowerCase();
}

function dentroSemCaixa(caminho, pasta) {
  return dentro(normalizarCaminho(caminho, '/').toLowerCase(), normalizarCaminho(pasta, '/').toLowerCase());
}

function dentroEstrito(caminho, pasta) {
  return dentro(caminho, pasta) && !dentro(pasta, caminho);
}

// O arquivo de estado da missão: apagá-lo ou reescrevê-lo desliga a guarda.
// Em minúsculas, com a forma lexical e a real (links resolvidos) do caminho configurado.
function arquivosEstado(ctx) {
  const configurado = normalizarCaminho(arquivoEstado(), '/');
  const lista = [configurado, caminhoReal(configurado) ?? configurado, normalizarCaminho('.claude/state/missao.json', ctx.raiz)];
  return [...new Set(lista.map((e) => e.toLowerCase()))];
}

function pastaDe(caminho) {
  const i = caminho.lastIndexOf('/');
  if (i <= 0) return '/';
  const p = caminho.slice(0, i);
  return /^[a-z]:$/i.test(p) ? `${p}/` : p;
}

// Glob de shell -> expressão regular sobre o caminho normalizado, sem diferenciar maiúsculas.
function globParaRegex(glob) {
  let re = '';
  for (let i = 0; i < glob.length; i++) {
    const ch = glob[i];
    if (ch === '*') {
      if (glob[i + 1] === '*') { re += '.*'; i += 1; } else re += '[^/]*';
    } else if (ch === '?') re += '[^/]';
    else if (ch === '[') {
      const fim = glob.indexOf(']', i + 2);
      if (fim < 0) { re += '\\['; continue; }
      let classe = glob.slice(i + 1, fim).replace(/\\/g, '\\\\');
      if (classe.startsWith('!')) classe = `^${classe.slice(1)}`;
      re += `[${classe}]`;
      i = fim;
    } else re += ch.replace(/[.+^${}()|\\\]]/g, '\\$&');
  }
  return new RegExp(`^${re}$`, 'i');
}

// O alvo (normalizado; pode ser glob) atinge o estado da missão?
// `remocao`: o alvo e tudo abaixo dele somem; um glob que possa casar a pasta de estado ou o arquivo
// de estado bloqueia; glob dentro da pasta de estado só passa em planos/ ou evidencias/.
// Pastas de estado (lexical e real), em minúsculas: a do arquivo configurado e `<raiz>/.claude/state`.
function pastasEstado(ctx) {
  const lexical = normalizarCaminho('.claude/state', ctx.raiz);
  const lista = [...arquivosEstado(ctx).map(pastaDe), lexical, caminhoReal(lexical) ?? lexical];
  return [...new Set(lista.map((e) => e.toLowerCase()))];
}

function tocaEstado(n, modo, ctx) {
  const estados = arquivosEstado(ctx);
  if (!GLOB.test(n)) {
    if (estados.some((e) => mesmoCaminho(n, e) || (modo === 'remocao' && dentroSemCaixa(e, n)))) return true;
    // A pasta de estado, um ancestral dela, ou qualquer caminho dentro dela fora de planos/ e evidencias/
    // (cópia recursiva, rsync, tar -C e unzip -d sobre ela forjam o estado).
    return pastasEstado(ctx).some((pasta) => dentroSemCaixa(pasta, n)
      || (dentroSemCaixa(n, pasta) && !['planos', 'evidencias'].some((s) => dentroSemCaixa(n, `${pasta}/${s}`))));
  }
  const re = globParaRegex(n.toLowerCase());
  for (const e of estados) {
    // O arquivo de estado e todas as pastas acima dele.
    const candidatos = [e];
    for (let p = pastaDe(e); ; p = pastaDe(p)) {
      candidatos.push(p);
      if (pastaDe(p) === p) break;
    }
    if (candidatos.some((c) => re.test(c))) return true;
    const pasta = pastaDe(e);
    const prefixo = pastaDe(n.slice(0, n.search(/[*?[]/) + 1));
    if (dentroSemCaixa(prefixo, pasta)) {
      const liberadas = ['planos', 'evidencias'].map((s) => `${pasta}/${s}`);
      if (!liberadas.some((l) => dentroSemCaixa(prefixo, l))) return true;
    }
  }
  return false;
}

const LIMITE_ALTERNATIVAS = 64;

// Expande chaves de um nível (repetido para várias chaves): "*.{cs,key}" -> "*.cs", "*.key".
// `truncada` indica que a expansão parou no limite: quem chama deve falhar fechado.
function expandirChaves(glob) {
  let alternativas = [glob];
  for (let i = 0; i < 8; i++) {
    const proxima = [];
    let mudou = false;
    for (const a of alternativas) {
      const m = /\{([^{}]*)\}/.exec(a);
      if (!m) { proxima.push(a); continue; }
      mudou = true;
      for (const opcao of m[1].split(',')) proxima.push(a.slice(0, m.index) + opcao + a.slice(m.index + m[0].length));
    }
    if (proxima.length > LIMITE_ALTERNATIVAS) {
      return { alternativas: proxima.slice(0, LIMITE_ALTERNATIVAS), truncada: true };
    }
    alternativas = proxima;
    if (!mudou) return { alternativas, truncada: false };
  }
  return { alternativas, truncada: alternativas.some((a) => /\{[^{}]*\}/.test(a)) };
}

// Globs podem esconder o nome ("*.{pem,key}", ".e[n]v*"): expande, tira `[ ] ? *` e aplica a regra de segredo.
function globSuspeito(texto) {
  const { alternativas, truncada } = expandirChaves(texto);
  if (truncada) return true;
  return alternativas.some((alt) => {
    const limpo = alt.replace(/[[\]?*]/g, '');
    const nome = limpo.replace(/\\/g, '/').split('/').pop().toLowerCase();
    return ehSegredo(alt) || ehSegredo(limpo) || nome.startsWith('secret');
  });
}

// Um segmento de glob pode casar segredo? Nomes (`.env*`, `id_rsa*`, `credenciais`, `secrets*`) são testados
// desde o início do segmento, com recheio curto (`*` casa `.env`). Extensões (`.pem`, `.key`, `.pfx`, `.p12`)
// só quando o segmento tem ponto, com cada prefixo do trecho literal inicial (`x.p1?` testa `x.p12`;
// `[a-z]*.pem` testa `a.pem`). Glob sem ponto não é tratado como extensão (`conf*` não testa `conf.pem`).
const NOMES_SEGREDO = ['.env', '.env.local', 'id_rsa', 'id_rsa.pub', 'id_ed25519', 'id_ecdsa', 'credenciais', 'secrets',
  'secrets.json'];
const EXTENSOES_SEGREDO = ['.pem', '.key', '.pfx', '.p12'];
function segmentoPodeCasarSegredo(seg) {
  const re = globParaRegex(seg);
  if (NOMES_SEGREDO.some((n) => re.test(n))) return true;
  if (!seg.includes('.')) return false;
  const literal = seg.slice(0, seg.search(/[*?[]/));
  for (let k = 0; k <= literal.length; k++) {
    for (const recheio of ['', 'a', '0', 'aa']) {
      if (EXTENSOES_SEGREDO.some((e) => re.test(literal.slice(0, k) + recheio + e))) return true;
    }
  }
  return false;
}

// Glob (`*`, `?`, `[`) que, como regex, possa casar um nome de segredo, o arquivo de estado da missão ou a
// pasta `.claude/state`: falha fechada (`cat .e*`, `cat src/*`, `ls .claude/st?te`). `ls src/*.cs` passa.
function globPodeCasarSegredo(palavra, estado) {
  if (!GLOB.test(palavra) || /\s/.test(palavra)) return false;
  const { alternativas, truncada } = expandirChaves(palavra);
  if (truncada) return true;
  const estados = arquivosEstado(estado.ctx);
  for (const bruta of alternativas) {
    for (const alt of [bruta, ...(bruta.includes('=') ? [bruta.slice(bruta.indexOf('=') + 1)] : [])]) {
      if (!GLOB.test(alt)) continue;
      for (const seg of alt.replace(/\\/g, '/').split('/')) {
        if (GLOB.test(seg) && segmentoPodeCasarSegredo(seg)) return true;
      }
      for (const d of estado.dirs) {
        const re = globParaRegex(normalizarCaminho(alt, d).toLowerCase());
        if (estados.some((e) => re.test(e) || re.test(pastaDe(e)))) return true;
      }
    }
  }
  return false;
}

// Fora da raiz, um subagente da esteira só toca estes caminhos (temporários, dispositivos padrão,
// programas do sistema e o SDK/pacotes do .NET).
const HOME = homedir().replace(/\\/g, '/');
const FORA_PERMITIDOS = ['/tmp', '/private/tmp', '/dev/null', '/dev/stdin', '/dev/stdout', '/dev/stderr', '/usr', '/bin',
  '/opt/homebrew', '/usr/local/share/dotnet', '/Library/Developer', `${HOME}/.nuget`, `${HOME}/.dotnet`];

// `~` e `~/x` viram a pasta do usuário; `~outro` não é resolvido (null: falha fechada).
function expandirTil(palavra) {
  if (!palavra.startsWith('~')) return palavra;
  if (palavra === '~' || palavra.startsWith('~/')) return HOME + palavra.slice(1);
  return null;
}

// Caminho absoluto normalizado dentro da raiz ou na lista permitida?
function caminhoPermitidoSubagente(n, raiz) {
  return dentro(n, normalizarCaminho(raiz, '/')) || FORA_PERMITIDOS.some((f) => dentro(n, normalizarCaminho(f, '/')));
}

function decidirLeitura(ferramenta, entrada, evento, ctx) {
  const cwd = evento.cwd ?? ctx.raiz;
  const texto = (v) => (typeof v === 'string' && v !== '' ? v : null);
  let achado;
  if (ferramenta === 'Read') {
    const f = texto(entrada.file_path);
    if (f && daEsteira(evento)) {
      const expandido = expandirTil(f);
      if (expandido === null || !caminhoPermitidoSubagente(normalizarCaminho(expandido, cwd), ctx.raiz)) {
        return bloqueio(`subagente da esteira não lê fora da raiz do repositório (${f}).`);
      }
    }
    if (f && (ehSegredo(f) || ehSegredo(normalizarCaminho(f, cwd)))) achado = f;
  } else {
    const candidatos = ferramenta === 'Grep'
      ? [entrada.path, entrada.glob]
      : [entrada.path, entrada.glob, entrada.pattern];
    const caminhoBusca = texto(entrada.path);
    if (caminhoBusca && caminhoBusca.startsWith('~')) {
      return bloqueio(`a missão não busca fora da raiz do repositório (${caminhoBusca}).`);
    }
    if (caminhoBusca && !dentro(normalizarCaminho(caminhoBusca, cwd), ctx.raiz)) {
      return bloqueio(`a missão não busca fora da raiz do repositório (${caminhoBusca}).`);
    }
    // O `pattern` do Grep é regex de conteúdo (a segurança procura `\.env`, `PRIVATE KEY`...): não é caminho.
    achado = candidatos.map(texto).find((c) => c && (ehSegredo(c) || globSuspeito(c)));
  }
  return achado ? bloqueio(`a missão não lê arquivos de segredo (${achado}).`) : LIBERA;
}

const MOTIVO_INATIVA = 'missão inativa ou expirada; devolva RESULTADO: bloqueado.';

// Subagente da esteira (`agent_type` missao-*): só trabalha com missão válida.
export function daEsteira(evento) {
  const tipo = evento?.agent_type;
  return typeof tipo === 'string' && /(^|:)missao-/i.test(tipo);
}

export function decidir(evento, missao, ctx) {
  if (missao === null) return daEsteira(evento) ? bloqueio(MOTIVO_INATIVA) : LIBERA;
  const ferramenta = evento.tool_name;
  const entrada = evento.tool_input ?? {};
  if (ferramenta === 'Read' || ferramenta === 'Grep' || ferramenta === 'Glob') {
    return decidirLeitura(ferramenta, entrada, evento, ctx);
  }
  if (FERRAMENTAS_ESCRITA.has(ferramenta)) return decidirEscrita(entrada, evento, ctx);
  if (ferramenta === 'Bash') return decidirBash(entrada, evento, missao, ctx);
  if (typeof ferramenta === 'string' && ferramenta.startsWith('mcp__') && !ferramenta.startsWith('mcp__github__')
    && ferramenta.toLowerCase().includes('github')) {
    return bloqueio(`servidor GitHub sem regra na missão (${ferramenta}).`);
  }
  if (typeof ferramenta === 'string' && ferramenta.startsWith('mcp__github__')) {
    return decidirGithub(ferramenta.slice('mcp__github__'.length), entrada, missao);
  }
  return LIBERA;
}

// ---------- GitHub MCP ----------

const DONO_REPO = 'lucas-eedu';
const NOME_REPO = 'valdren';
const LEITURA_GITHUB = new Set(['issue_read', 'pull_request_read', 'actions_get', 'actions_list', 'projects_list', 'projects_get']);
const ESCRITA_GITHUB = new Set(['issue_write', 'add_issue_comment', 'update_issue_comment', 'sub_issue_write',
  'pull_request_review_write', 'add_comment_to_pending_review', 'add_reply_to_pull_request_comment',
  'update_pull_request_branch', 'create_pull_request', 'update_pull_request']);

const igualSemCaixa = (a, b) => typeof a === 'string' && a.toLowerCase() === b;
const repoDaMissao = (e) => igualSemCaixa(e.owner, DONO_REPO) && igualSemCaixa(e.repo, NOME_REPO);
// Inteiro positivo: número inteiro > 0 ou texto só de dígitos; qualquer outra forma vira NaN.
const inteiroPositivo = (v) => {
  const n = typeof v === 'number' ? v : (typeof v === 'string' && /^\d+$/.test(v) ? Number(v) : NaN);
  return Number.isInteger(n) && n > 0 ? n : NaN;
};
const METODOS_PROJETO = new Set(['add_project_item', 'update_project_item', 'delete_project_item']);

function decidirGithub(metodo, entrada, missao) {
  if (/^(get_|list_|search_)/.test(metodo) || LEITURA_GITHUB.has(metodo)) return LIBERA;
  if (ESCRITA_GITHUB.has(metodo)) {
    if (!repoDaMissao(entrada)) return bloqueio(`escrita no GitHub só em ${DONO_REPO}/${NOME_REPO} (${metodo}).`);
    if (metodo === 'create_pull_request' && entrada.base !== 'develop') return bloqueio('PR só com base develop.');
    if (metodo === 'update_pull_request' && entrada.base !== undefined && entrada.base !== null
      && entrada.base !== 'develop') return bloqueio('PR só com base develop.');
    return LIBERA;
  }
  if (metodo === 'projects_write') {
    if (!METODOS_PROJETO.has(entrada.method)) return bloqueio('projects_write só para itens do projeto.');
    if (!igualSemCaixa(entrada.owner, DONO_REPO) || inteiroPositivo(entrada.project_number) !== 1) {
      return bloqueio(`projects_write só no projeto 1 de ${DONO_REPO}.`);
    }
    return LIBERA;
  }
  if (metodo === 'merge_pull_request') {
    const numero = inteiroPositivo(entrada.pullNumber);
    const registrado = Array.isArray(missao.prs) && missao.prs.some((p) => inteiroPositivo(p?.numero) === numero);
    const sha = missao.shaAprovado;
    if (!repoDaMissao(entrada)) return bloqueio(`merge só em ${DONO_REPO}/${NOME_REPO}.`);
    if (!Number.isInteger(numero) || !registrado) return bloqueio('merge só de PR registrado na missão.');
    if (entrada.merge_method !== 'squash') return bloqueio('merge só com merge_method squash.');
    if (typeof sha !== 'string' || sha === '' || entrada.expectedHeadSha !== sha) {
      return bloqueio('merge exige expectedHeadSha igual ao SHA aprovado.');
    }
    return LIBERA;
  }
  return bloqueio(`método do GitHub não permitido na missão (${metodo}).`);
}

// ---------- Bash: análise do comando ----------

// Analisa o texto como o shell faria, sem executar: separa comandos por `&&`, `||`, `;`, `|`, `&`,
// quebra de linha e parênteses; remove aspas e barras invertidas; separa redirecionamentos;
// segmenta também o conteúdo de `$(...)`, crases e `<(...)`; trata corpo de heredoc como dado
// (mas segmenta substituições no corpo quando o delimitador não tem aspas).
function analisar(texto, inicio, fim, saida) {
  let palavras = [];
  let palavra = null;
  let citada = false;
  let esperandoDelimitador = null;
  let heredocs = [];
  let parenteses = 0;
  let i = inicio;

  const juntar = (t) => { palavra = (palavra ?? '') + t; };
  // Expansão de parâmetro fora de aspas simples (`$x`, `${…}`, `$1`, `$?`, `$#`, `$@`, `$*`, `$$`; no zsh também
  // `$=x`, `$^x`, `$+x`, `$~x`): o valor só existe em tempo de execução. `$(` e `$((` são substituições.
  const marcarExpansao = (k) => {
    if (/[A-Za-z_0-9{?#@*$!=^+~-]/.test(texto[k + 1] ?? '')) saida.expansao = true;
  };
  const fecharPalavra = () => {
    if (palavra === null) return;
    if (esperandoDelimitador) {
      heredocs.push({ delimitador: palavra, expande: !citada, tabs: esperandoDelimitador.tabs });
      esperandoDelimitador = null;
    }
    palavras.push(palavra);
    palavra = null;
    citada = false;
  };
  const fecharComando = () => {
    fecharPalavra();
    if (palavras.length) saida.push(palavras);
    palavras = [];
  };
  // Substituição `$(`/`<(`/`>(` (a partir de `abre`) ou crase: segmenta o conteúdo e devolve o texto bruto.
  const substituir = (abre, tamanho, fecho) => {
    const j = analisar(texto, abre + tamanho, fecho, saida);
    return { bruto: texto.slice(abre, j), proximo: j };
  };
  const consumirHeredocs = (k) => {
    for (const h of heredocs) {
      let corpo = '';
      while (k < texto.length) {
        let e = texto.indexOf('\n', k);
        if (e < 0) e = texto.length;
        const linha = texto.slice(k, e);
        k = e + 1;
        if ((h.tabs ? linha.replace(/^\t+/, '') : linha) === h.delimitador) break;
        corpo += `${linha}\n`;
      }
      if (h.expande) segmentarSubstituicoes(corpo, saida);
    }
    heredocs = [];
    return Math.min(k, texto.length);
  };

  while (i < texto.length) {
    const ch = texto[i];
    const prox = texto[i + 1];
    if (fim === '`' && ch === '`') { fecharComando(); return i + 1; }
    if (fim === ')' && ch === ')' && parenteses === 0) { fecharComando(); return i + 1; }
    if (ch === '\\') {
      if (prox === '\n') { i += 2; continue; }
      juntar(prox ?? '');
      citada = true;
      i += 2;
      continue;
    }
    if (ch === '$' && (prox === "'" || prox === '"')) {
      if (prox === '"') { i += 1; continue; } // `$"…"`: o `$` some e as aspas duplas seguem
      // `$'…'`: sem barra invertida, é igual a aspas simples; com escapes, mantém o texto bruto
      // (com o `$'`) para que a regra falhe fechada.
      let k = i + 2;
      while (k < texto.length && texto[k] !== "'") k += texto[k] === '\\' ? 2 : 1;
      const conteudo = texto.slice(i + 2, k);
      juntar(conteudo.includes('\\') ? texto.slice(i, k + 1) : conteudo);
      citada = true;
      i = k + 1;
      continue;
    }
    if (ch === "'") {
      let j = texto.indexOf("'", i + 1);
      if (j < 0) j = texto.length;
      juntar(texto.slice(i + 1, j));
      citada = true;
      i = j + 1;
      continue;
    }
    if (ch === '"') {
      juntar('');
      citada = true;
      i += 1;
      while (i < texto.length && texto[i] !== '"') {
        const c = texto[i];
        if (c === '\\' && '"\\$`\n'.includes(texto[i + 1] ?? '')) {
          if (texto[i + 1] !== '\n') juntar(texto[i + 1]);
          i += 2;
        } else if (c === '$' && texto[i + 1] === '(') {
          const r = substituir(i, 2, ')');
          juntar(r.bruto);
          i = r.proximo;
        } else if (c === '`') {
          const r = substituir(i, 1, '`');
          juntar(r.bruto);
          i = r.proximo;
        } else {
          if (c === '$') marcarExpansao(i);
          juntar(c);
          i += 1;
        }
      }
      i += 1;
      continue;
    }
    if ((ch === '$' && prox === '(') || ch === '`') {
      const r = ch === '`' ? substituir(i, 1, '`') : substituir(i, 2, ')');
      juntar(r.bruto);
      i = r.proximo;
      continue;
    }
    if (ch === '#' && palavra === null) {
      while (i < texto.length && texto[i] !== '\n') i += 1;
      continue;
    }
    if (ch === '\n') {
      fecharComando();
      i = consumirHeredocs(i + 1);
      continue;
    }
    if (ch === ' ' || ch === '\t' || ch === '\r') { fecharPalavra(); i += 1; continue; }
    if (ch === ';') { fecharComando(); i += prox === ';' ? 2 : 1; continue; }
    if (ch === '|') { fecharComando(); i += prox === '|' || prox === '&' ? 2 : 1; continue; }
    if (ch === '&' && prox !== '>') { fecharComando(); i += prox === '&' ? 2 : 1; continue; }
    if (ch === '(') { fecharComando(); parenteses += 1; i += 1; continue; }
    if (ch === ')') { fecharComando(); if (parenteses > 0) parenteses -= 1; i += 1; continue; }
    if (ch === '<' || ch === '>' || ch === '&') {
      if ((ch === '<' || ch === '>') && prox === '(') {
        fecharPalavra();
        const r = substituir(i, 2, ')');
        palavras.push(r.bruto);
        i = r.proximo;
        continue;
      }
      let op = '';
      if (palavra !== null && !citada && /^\d+$/.test(palavra)) { op = palavra; palavra = null; } else fecharPalavra();
      if (ch === '&') { op += '&'; i += 1; }
      if (texto[i] === '<') {
        if (texto.startsWith('<<<', i)) { op += '<<<'; i += 3; }
        else if (texto.startsWith('<<', i)) {
          op += '<<';
          i += 2;
          if (texto[i] === '-') { op += '-'; i += 1; }
          esperandoDelimitador = { tabs: op.endsWith('-') };
        } else if (texto[i + 1] === '>') { op += '<>'; i += 2; }
        else { op += '<'; i += 1; }
      } else {
        op += '>';
        i += 1;
        if (texto[i] === '>' || texto[i] === '|') { op += texto[i]; i += 1; }
      }
      if (texto[i] === '&' && !op.startsWith('&')) {
        op += '&';
        i += 1;
        while (/[\d-]/.test(texto[i] ?? '')) { op += texto[i]; i += 1; }
      }
      palavras.push(op);
      continue;
    }
    if (ch === '$') marcarExpansao(i);
    juntar(ch);
    i += 1;
  }
  fecharComando();
  return texto.length;
}

// Corpo de heredoc sem aspas no delimitador: `$(...)` e crases ainda executam.
function segmentarSubstituicoes(corpo, saida) {
  let k = 0;
  while (k < corpo.length) {
    if (corpo[k] === '\\') { k += 2; continue; }
    if (corpo[k] === '$' && corpo[k + 1] === '(') { k = analisar(corpo, k + 2, ')', saida); continue; }
    if (corpo[k] === '`') { k = analisar(corpo, k + 1, '`', saida); continue; }
    k += 1;
  }
}

export function segmentar(comando) {
  const saida = [];
  analisar(String(comando), 0, null, saida);
  return saida;
}

// ---------- Bash: regras ----------

const MOTIVO_GH = 'o CLI gh não é usado na missão; GitHub só pelo MCP.';
const MOTIVO_PUSH = 'push só da branch da missão: git push -u origin <feature|fix>/<issue>-<slug>.';
const MOTIVO_PROTEGIDO = 'a missão não altera .claude/, .github/workflows/, o estado da missão nem a configuração do git.';
const MOTIVO_GIT_CONFIG = 'a missão não altera configuração do git que desvia o push (alias, remote, url, push, branch, include).';
// Chaves que desviam o push ou executam programas (ganchos, editores, filtros, credenciais).
const CHAVE_GIT_PERIGOSA = new RegExp('^((alias|remote|url|push|branch|include|includeif|filter|credential|clean)\\.'
  + '|(core\\.(hookspath|editor|pager|sshcommand|fsmonitor)|sequence\\.editor|diff\\.external)$)', 'i');
const chaveGitPerigosa = (kv) => CHAVE_GIT_PERIGOSA.test(String(kv ?? '').split('=')[0]);
const REDIR_ESCRITA = /^(\d*|&)(>|>>|>\||<>)$|^(\d*)>&$/;
const REDIR_LEITURA = /^\d*(<|<<|<<-|<<<)$/;
const REDIR_DUPLICACAO = /^\d*[<>]&[\d-]+$/;
const SUBCOMANDOS_DO_VIGIA = new Set(['ativar', 'desativar', 'aprovar-sha', 'registrar-pr']);
const SUBCOMANDOS_GH = new Set(['pr', 'issue', 'api', 'auth', 'repo', 'run', 'workflow', 'release', 'gist', 'secret',
  'variable', 'label', 'search', 'browse', 'codespace', 'extension', 'alias', 'config', 'ssh-key', 'gpg-key',
  'project', 'ruleset', 'cache', 'attestation', 'status', 'org']);
const SHELLS = ['bash', 'sh', 'zsh', 'dash', 'ksh'];
const GLOB = /[*?[]/;
const MAX_ANINHAMENTO = 5;

const ehOpcao = (a) => typeof a === 'string' && a.startsWith('-') && a !== '-';
const ehAbsoluto = (a) => /^([a-zA-Z]:)?[\\/]|^~/.test(a);
const temSubstituicao = (a) => /\$\(|`|[<>]\(/.test(a);

function nomeExecutavel(palavra) {
  return String(palavra).split(/[\\/]/).pop().toLowerCase().replace(/\.exe$/, '');
}

function posicionais(args) {
  const saida = [];
  let soPosicionais = false;
  for (const a of args) {
    if (soPosicionais || !ehOpcao(a)) saida.push(a);
    else if (a === '--') soPosicionais = true;
  }
  return saida;
}

function opcoesAntesDeFim(args) {
  const i = args.indexOf('--');
  return (i < 0 ? args : args.slice(0, i)).filter(ehOpcao);
}

// Pula atribuições `VAR=x` e prefixos que só executam o comando seguinte.
function separarExecutavel(palavras) {
  let i = 0;
  const pularOpcoes = (comValor = []) => {
    while (ehOpcao(palavras[i])) i += comValor.includes(palavras[i]) ? 2 : 1;
  };
  while (i < palavras.length) {
    const w = palavras[i];
    if (/^[A-Za-z_][A-Za-z0-9_]*\+?=/.test(w)) { i += 1; continue; }
    const nome = nomeExecutavel(w);
    if (['!', '{', '}', 'then', 'do', 'else', 'elif', 'if', 'while', 'until', 'nohup', 'builtin'].includes(nome)) { i += 1; continue; }
    if (nome === 'time') { i += 1; pularOpcoes(); continue; }
    if (nome === 'exec') { i += 1; pularOpcoes(['-a']); continue; }
    if (nome === 'nice') { i += 1; pularOpcoes(['-n']); continue; }
    if (nome === 'sudo') { i += 1; pularOpcoes(['-u', '-g', '-h', '-p', '-C', '-U', '-r', '-t', '-D']); continue; }
    if (nome === 'timeout') { i += 1; pularOpcoes(['-s', '-k', '--signal', '--kill-after']); i += 1; continue; }
    if (nome === 'command') {
      if (palavras[i + 1] === '-v' || palavras[i + 1] === '-V') break;
      i += 1;
      pularOpcoes();
      continue;
    }
    if (nome === 'env') {
      i += 1;
      while (ehOpcao(palavras[i]) || /^[A-Za-z_][A-Za-z0-9_]*=/.test(palavras[i] ?? '')) {
        const o = palavras[i];
        if (o === '-S' || o === '--split-string' || o.startsWith('--split-string=') || /^-[^-]*S/.test(o)) {
          return { exe: 'env', args: palavras.slice(i), textoInterno: palavras.slice(i + 1).join(' ') };
        }
        i += ['-u', '--unset', '-C', '--chdir'].includes(o) ? 2 : 1;
      }
      continue;
    }
    break;
  }
  return { exe: nomeExecutavel(palavras[i] ?? ''), args: palavras.slice(i + 1), indice: i };
}

// `fs.globSync` existe a partir do Node 22; sem ele, falha fechada (null).
function expandirGlob(padrao, dir) {
  try {
    return fs.globSync(padrao.replace(/\*\*+/g, '*'), { cwd: dir });
  } catch {
    return null;
  }
}

// Nomes de metadados do git que, numa worktree, viram um repositório falso (`--git-dir=<wt>/g`).
const METADADOS_GIT = new Set(['config', 'commondir', 'gitdir', 'head']);
const PASTAS_CODIGO = new Set(['src', 'tests', 'client', 'docs']);

function caminhoProtegido(n, modo, ctx) {
  if (ehProtegido(n)) return true;
  const l = n.toLowerCase();
  // Qualquer segmento `.git` (arquivo gitdir da worktree, pasta do repositório, worktrees/, commondir...).
  if (/(^|\/)\.git(\/|$)/.test(l)) return true;
  const worktrees = normalizarCaminho('.worktrees', ctx.raiz).toLowerCase();
  if (dentroEstrito(l, worktrees)) {
    const partes = l.slice(worktrees.length + 1).split('/');
    const resto = partes.slice(1);
    if (resto.length >= 1 && METADADOS_GIT.has(resto[resto.length - 1])
      && !(resto.length >= 2 && PASTAS_CODIGO.has(resto[0]))) return true;
  }
  // Configuração e ganchos do git: desviam o push ou executam código no próximo commit.
  if (/\/\.git\/(config|config\.worktree)$/.test(l) || /\/\.git\/hooks(\/|$)/.test(l)) return true;
  if (/\/\.git\/worktrees\/[^/]+\/(config|config\.worktree)$/.test(l) || /\/\.git\/worktrees\/[^/]+\/hooks(\/|$)/.test(l)) return true;
  if (/\/\.gitconfig$/.test(l) || /\/git\/config$/.test(l)) return true;
  return tocaEstado(n, modo, ctx);
}

// modo `destino`: o caminho em si é escrito; modo `remocao`: o caminho e tudo abaixo dele somem.
function verificarAlvo(alvo, modo, dirs, estado) {
  if (temSubstituicao(alvo)) return bloqueio(`destino calculado em tempo de execução (${alvo}).`);
  if (estado.desconhecido && !ehAbsoluto(alvo)) {
    return bloqueio(`diretório de trabalho desconhecido depois de cd; use caminho absoluto (${alvo}).`);
  }
  const { alternativas, truncada } = expandirChaves(alvo);
  if (truncada) return bloqueio(`expansão de chaves grande demais (${alvo}).`);
  for (const alt of alternativas) {
    for (const d of dirs) {
      const n = normalizarCaminho(alt, d);
      if (caminhoProtegido(n, modo, estado.ctx)) return bloqueio(MOTIVO_PROTEGIDO);
      if (!GLOB.test(alt)) {
        // Pelo caminho real também (link para .claude/state, .git...).
        const real = caminhoReal(n);
        if (real === null) return bloqueio(`link simbólico quebrado ou em laço no caminho (${alvo}).`);
        if (real !== n && caminhoProtegido(real, modo, estado.ctx)) return bloqueio(MOTIVO_PROTEGIDO);
        continue;
      }
      const achados = expandirGlob(alt, d);
      if (achados === null) return bloqueio(`não foi possível expandir o glob (${alt}).`);
      if (achados.some((m) => caminhoProtegido(normalizarCaminho(m, d), modo, estado.ctx))) return bloqueio(MOTIVO_PROTEGIDO);
    }
  }
  return null;
}

function verificarAlvos(alvos, modo, dirs, estado) {
  for (const alvo of alvos) {
    const r = verificarAlvo(alvo, modo, dirs, estado);
    if (r) return r;
  }
  return null;
}

// Destinos de escrita e remoção de programas comuns.
function alvosDeEscrita(exe, args) {
  const pos = posicionais(args);
  const destino = [];
  const remocao = [];
  const valorDe = (curta, longa) => {
    for (let k = 0; k < args.length; k++) {
      if (args[k] === curta || args[k] === longa) return args[k + 1];
      if (args[k].startsWith(`${longa}=`)) return args[k].slice(longa.length + 1);
    }
    return undefined;
  };
  switch (exe) {
    case 'tee': case 'touch': case 'truncate': case 'chmod': case 'chown': case 'chgrp': case 'ln': case 'mkdir':
      destino.push(...pos);
      break;
    case 'rm': case 'rmdir': case 'unlink': case 'shred':
      remocao.push(...pos);
      break;
    case 'cp': case 'install': case 'mv': {
      const t = valorDe('-t', '--target-directory');
      if (t !== undefined) destino.push(t);
      else if (pos.length) destino.push(pos[pos.length - 1]);
      if (exe === 'mv') remocao.push(...(t !== undefined ? pos : pos.slice(0, -1)));
      break;
    }
    case 'sed': case 'perl':
      if (args.some((a) => a.startsWith('--in-place') || /^-[^-]*i/.test(a))) destino.push(...pos);
      break;
    case 'dd':
      destino.push(...args.filter((a) => a.startsWith('of=')).map((a) => a.slice(3)));
      break;
    case 'rsync': case 'ditto':
      if (pos.length) destino.push(pos[pos.length - 1]);
      break;
    case 'tar': {
      // Extração: o destino é cada `-C`/`--directory` ou, sem eles, o diretório de trabalho.
      const extrai = args.some((a) => a === '--extract' || a === '--get' || /^-[A-Za-z]*x/.test(a))
        || /^[A-Za-z]*x[A-Za-z]*$/.test(args[0] ?? '');
      if (!extrai) break;
      const dirs = [];
      args.forEach((a, k) => {
        if (a === '-C' || a === '--directory') dirs.push(args[k + 1]);
        else if (a.startsWith('--directory=')) dirs.push(a.slice(12));
        else if (/^-C./.test(a)) dirs.push(a.slice(2));
      });
      destino.push(...(dirs.filter((d) => typeof d === 'string').length ? dirs.filter((d) => typeof d === 'string') : ['.']));
      break;
    }
    case 'unzip': {
      const dirs = [];
      args.forEach((a, k) => {
        if (a === '-d') dirs.push(args[k + 1]);
        else if (/^-d./.test(a)) dirs.push(a.slice(2));
      });
      destino.push(...(dirs.filter((d) => typeof d === 'string').length ? dirs.filter((d) => typeof d === 'string') : ['.']));
      break;
    }
    case 'find':
      if (args.includes('-delete')) {
        for (const a of args) {
          if (ehOpcao(a) || a === '(' || a === '!') break;
          remocao.push(a);
        }
      }
      break;
    default:
      break;
  }
  return { destino, remocao };
}

function regraRmRecursivo(args, dirs, estado) {
  const opcoes = opcoesAntesDeFim(args);
  const curtas = opcoes.filter((o) => !o.startsWith('--')).join('');
  const recursivo = opcoes.includes('--recursive') || /[rR]/.test(curtas);
  const forcado = opcoes.includes('--force') || curtas.includes('f');
  if (!recursivo || !forcado) return null;
  const raiz = estado.ctx.raiz;
  const worktrees = normalizarCaminho('.worktrees', raiz);
  const pastaEstado = normalizarCaminho('.claude/state', raiz);
  const motivo = (alvo) => bloqueio(`rm recursivo e forçado só dentro de .worktrees/ ou .claude/state/ (${alvo}).`);
  for (const alvo of posicionais(args)) {
    if (/[$`]/.test(alvo)) return motivo(alvo);
    if (estado.desconhecido && !ehAbsoluto(alvo)) return motivo(alvo);
    const { alternativas, truncada } = expandirChaves(alvo);
    if (truncada) return motivo(alvo);
    for (const alt of alternativas) {
      for (const d of dirs) {
        const n = normalizarCaminho(alt, d);
        const permitido = dentroEstrito(n, worktrees) || (dentroEstrito(n, pastaEstado) && !GLOB.test(alt));
        if (!permitido) return motivo(alvo);
      }
    }
  }
  return null;
}

// ln: alvo e nome do link dentro da raiz, fora de .claude/ e de .git/ (o link mudaria o destino real
// de escritas futuras). O alvo de um link simbólico é relativo à pasta do link: as duas bases valem.
function regraLn(args, dirs, estado) {
  const raiz = normalizarCaminho(estado.ctx.raiz, '/').toLowerCase();
  const pos = posicionais(args);
  const todos = [...pos, ...args.filter((a) => a.startsWith('--target-directory=')).map((a) => a.slice(19))];
  const motivo = (a) => bloqueio(`ln só dentro da raiz, fora de .claude/ e de .git/ (${a}).`);
  const bases = [...dirs];
  if (pos.length >= 2) for (const d of dirs) bases.push(pastaDe(normalizarCaminho(pos[pos.length - 1], d)));
  for (const a of todos) {
    if (/[$`~*?[]/.test(a) || temSubstituicao(a)) return motivo(a);
    if (estado.desconhecido && !ehAbsoluto(a)) return motivo(a);
    const { alternativas, truncada } = expandirChaves(a);
    if (truncada) return motivo(a);
    for (const alt of alternativas) {
      for (const b of bases) {
        const n = normalizarCaminho(alt, b).toLowerCase();
        if (!dentro(n, raiz) || /\/\.claude(\/|$)/.test(n) || /\/\.git(\/|$)/.test(n)) return motivo(a);
      }
    }
  }
  return null;
}

// Opções globais do git antes do subcomando: `-C` muda os diretórios; `-c` perigoso bloqueia.
function opcoesGlobaisGit(args, estado) {
  let dirs = estado.dirs;
  let desconhecido = estado.desconhecido;
  let arvoreTrocada = false;
  let i = 0;
  while (ehOpcao(args[i])) {
    const o = args[i];
    if (o === '-C') {
      const d = args[i + 1] ?? '';
      if (/[$`~]/.test(d)) desconhecido = true;
      else dirs = dirs.map((base) => normalizarCaminho(d, base));
      i += 2;
    } else if (o === '-c' || o === '--config-env') {
      if (chaveGitPerigosa(args[i + 1])) return { bloqueio: bloqueio(MOTIVO_GIT_CONFIG) };
      i += 2;
    } else if (o.startsWith('--config-env=')) {
      if (chaveGitPerigosa(o.slice('--config-env='.length))) return { bloqueio: bloqueio(MOTIVO_GIT_CONFIG) };
      i += 1;
    } else if (o === '--git-dir' || o === '--work-tree' || o === '--namespace' || o === '--super-prefix') {
      if (o !== '--namespace' && o !== '--super-prefix') arvoreTrocada = true;
      i += 2;
    } else {
      if (/^--(git-dir|work-tree)=/.test(o)) arvoreTrocada = true;
      i += 1;
    }
  }
  return { i, dirs, desconhecido, arvoreTrocada, bloqueio: null };
}

function regraGit(args, estado) {
  const globais = opcoesGlobaisGit(args, estado);
  if (globais.bloqueio) return globais.bloqueio;
  const { i, dirs, desconhecido, arvoreTrocada } = globais;
  const sub = args[i];
  const resto = args.slice(i + 1);
  if (typeof sub === 'string' && /^credential(-|$)/i.test(sub)) {
    return bloqueio(`a missão não lê credenciais do git (git ${sub}).`);
  }
  if (typeof sub === 'string' && /[$`*?[{]/.test(sub)) {
    return bloqueio(`subcomando do git com expansão, glob ou chaves (${sub}); escreva o nome literal.`);
  }
  const estadoGit = { ...estado, dirs, desconhecido };
  const naWorktree = () => !desconhecido && !arvoreTrocada && dirs.every((d) => dentroEstrito(d, normalizarCaminho('.worktrees', estado.ctx.raiz)));

  // `<rev>:<caminho>` e `:<n>:<caminho>` leem do repositório ou do índice: o trecho depois do último `:`
  // passa pela regra de segredo e do estado. Caminho com unidade do Windows (`C:\…`, `C:/…`) fica de fora;
  // `x::$DATA` já cai em ehSegredo na palavra inteira.
  for (let a of resto) {
    if (typeof a !== 'string') continue;
    if (ehOpcao(a)) {
      if (!a.includes('=')) continue;
      a = a.slice(a.indexOf('=') + 1);
    }
    if (!a.includes(':') || /^[a-zA-Z]:[\\/]/.test(a)) continue;
    const trecho = a.slice(a.lastIndexOf(':') + 1);
    if (trecho !== '' && (ehSegredo(trecho) || /(^|\/)\.claude\/state\/missao\.json$/i.test(trecho.replace(/\\/g, '/')))) {
      return bloqueio(`a missão não lê segredo nem o estado pelo git (${a}).`);
    }
  }
  // Índice: `git add` só numa worktree e nunca com -f/--force (o `.env` ignorado entraria no índice);
  // ler o índice (`diff --cached/--staged`, `grep --cached`, `show :…`, `cat-file :…`) só numa worktree.
  const opcoesSub = opcoesAntesDeFim(resto);
  if (sub === 'add') {
    if (opcoesSub.some((o) => o === '--force' || /^-[A-Za-z]*f/.test(o) || (o.startsWith('--fo') && '--force'.startsWith(o)))) {
      return bloqueio('git add -f/--force não é usado na missão (traria arquivos ignorados, como .env, para o índice).');
    }
    if (!naWorktree()) return bloqueio('git add só dentro de uma worktree em .worktrees/ (use git -C <worktree>).');
  }
  const leIndice = ((sub === 'diff' || sub === 'grep') && opcoesSub.some((o) => /^--(cached|staged)$/.test(o)))
    || ((sub === 'show' || sub === 'cat-file') && resto.some((a) => typeof a === 'string' && a.startsWith(':')));
  if (leIndice && !naWorktree()) return bloqueio('leitura do índice do git só dentro de uma worktree em .worktrees/.');

  switch (sub) {
    case 'push': {
      // Repositório e árvore só os da raiz ou de uma worktree: sem --git-dir/--work-tree e com o diretório
      // (cwd ou -C) na raiz ou dentro de .worktrees/<x>.
      const raizN = normalizarCaminho(estado.ctx.raiz, '/');
      const worktreesN = normalizarCaminho('.worktrees', raizN);
      if (arvoreTrocada || desconhecido
        || !dirs.every((d) => mesmoCaminho(d, raizN) || dentroEstrito(d, worktreesN))) {
        return bloqueio(`${MOTIVO_PUSH} Sem --git-dir/--work-tree e com o diretório na raiz ou numa worktree.`);
      }
      const k = resto[0] === '-u' || resto[0] === '--set-upstream' ? 1 : 0;
      const branch = new RegExp(`^(feature|fix)/${Number(estado.issue)}-[a-z0-9-]+$`);
      const ok = Number.isInteger(estado.issue) && resto.length === k + 2 && resto[k] === 'origin' && branch.test(resto[k + 1]);
      return ok ? null : bloqueio(MOTIVO_PUSH);
    }
    case 'send-pack': case 'http-push':
      return bloqueio(MOTIVO_PUSH);
    case 'difftool':
      if (resto.some((a) => /^--ex/.test(a) || /^-[A-Za-z]*x/.test(a))) {
        return bloqueio('git difftool --extcmd/-x executa um programa; não é usado na missão.');
      }
      return null;
    case 'rebase':
      if (resto.some((a) => /^-[A-Za-z]*x/.test(a) || /^--ex/.test(a))) {
        return bloqueio('git rebase -x/--exec executa comandos; não é usado na missão.');
      }
      return null;
    case 'submodule':
      if (resto.includes('foreach')) return bloqueio('git submodule foreach executa comandos; não é usado na missão.');
      return null;
    case 'config': {
      // Lista permitida: só leitura, nas formas exatas; qualquer outra forma pode gravar.
      let k = 0;
      while (['--global', '--local', '--show-origin'].includes(resto[k])) k += 1;
      const acao = resto.slice(k);
      const leitura = (acao.length === 1 && (acao[0] === '--list' || acao[0] === '-l'))
        || (acao.length === 2 && ['--get', '--get-all', '--get-regexp', 'get'].includes(acao[0]) && !ehOpcao(acao[1]));
      return leitura ? null : bloqueio('git config só para leitura: --get, --get-all, --get-regexp, get, --list ou -l.');
    }
    case 'remote': {
      const leitura = resto.length === 0 || ['-v', '--verbose', 'show', 'get-url'].includes(resto[0]);
      return leitura ? null : bloqueio('a missão não altera os remotos do git.');
    }
    case 'reset':
      if (resto.includes('--hard') && !naWorktree()) {
        return bloqueio('git reset --hard só dentro de uma worktree em .worktrees/ (use git -C <worktree>).');
      }
      return null;
    case 'clean': {
      // Com `clean.requireForce=false` até `git clean` sem -f apaga: qualquer forma só na worktree.
      const curtas = opcoesAntesDeFim(resto).filter((o) => !o.startsWith('--')).join('');
      if (/[xX]/.test(curtas)) return bloqueio('git clean nunca com -x ou -X (apaga arquivos ignorados, como o estado da missão).');
      if (!naWorktree()) return bloqueio('git clean só dentro de uma worktree em .worktrees/ (use git -C <worktree>).');
      return null;
    }
    case 'stash': {
      // Com não rastreados ou ignorados, o stash leva o estado da missão (pasta ignorada) embora.
      const opcoes = opcoesAntesDeFim(resto);
      const curtas = opcoes.filter((o) => !o.startsWith('--')).join('');
      const longaPerigosa = (o) => {
        const nome = o.slice(2).split('=')[0];
        return nome !== '' && ['all', 'include-untracked'].some((l) => l.startsWith(nome));
      };
      if (/[au]/.test(curtas) || opcoes.some((o) => o.startsWith('--') && longaPerigosa(o))) {
        return bloqueio('git stash sem -a/--all e sem -u/--include-untracked.');
      }
      return null;
    }
    case 'rm': case 'mv': case 'checkout': case 'restore':
      return verificarAlvos(posicionais(resto), 'destino', dirs, estadoGit);
    default:
      return null;
  }
}

// ---------- Bash: busca (grep, egrep, fgrep, rg, ugrep, git grep) ----------

// O padrão de busca é dado: não passa pela regra de segredo nem é reavaliado como comando. O padrão é
// o valor de `-e`/`--regexp` ou, sem eles (e sem `-f`/`--file`), o primeiro argumento que não é opção.
// Os demais argumentos que não são opção, e o arquivo de `-f`/`--file`, são caminhos: segredo, fora da
// raiz ou calculado em tempo de execução bloqueiam. Busca recursiva na raiz ou acima dela bloqueia.
// Só entram nas listas as opções com valor obrigatório em todas as versões (GNU, BSD): uma opção com
// valor que fique de fora só faz o padrão de verdade ser tratado como caminho (falha fechada); o
// contrário faria um caminho virar dado, por isso opções de valor opcional (`-C` do BSD, `--color`)
// ficam de fora.
const ESPEC_GREP = {
  curtas: 'efmABdD',
  longas: ['--regexp', '--file', '--max-count', '--after-context', '--before-context', '--include', '--exclude',
    '--exclude-dir'],
  proibidas: [],
  // `-r`/`-R` em qualquer grupo de opções curtas, `--recursive`/`--dereference-recursive` (e abreviações)
  // e `-d recurse`/`--directories=recurse`: falha fechada (um `r` dentro do grupo conta).
  recursivo: (args, dados) => args.some((a, j) => !dados.has(j)
    && (/^-[^-]*[rR]/.test(a) || /^--(rec|der)/.test(a) || /(^|=|^-d)recurse$/.test(a))),
};
const BUSCADORES = {
  grep: ESPEC_GREP,
  egrep: ESPEC_GREP,
  fgrep: ESPEC_GREP,
  // O rg busca recursivamente por padrão; `--pre` executa um programa em cada arquivo.
  rg: {
    curtas: 'efgtTmABCjMrEd',
    longas: ['--regexp', '--file', '--glob', '--iglob', '--type', '--type-not', '--type-add', '--type-clear',
      '--max-count', '--after-context', '--before-context', '--context', '--threads', '--max-columns', '--replace',
      '--encoding', '--max-depth', '--max-filesize', '--ignore-file', '--sort', '--sortr', '--pre-glob', '--engine'],
    proibidas: ['--pre', '--hostname-bin'],
    semPadrao: (args) => args.includes('--files') || args.includes('--type-list'),
    recursivo: () => true,
  },
  // O ugrep busca recursivamente sem caminho; filtros, pager, visualizador e configuração executam ou gravam.
  ugrep: {
    ...ESPEC_GREP,
    proibidas: ['--filter', '--pager', '--view', '--save-config', '--config'],
    proibidasCurtas: 'Q',
    recursivo: () => true,
  },
};
// git grep: sempre recursivo, mas só em arquivos rastreados; `--untracked`, `--no-index` e
// `--no-exclude-standard` (e abreviações) alcançam arquivos ignorados, como `.env`. `-O`/`--open-files-in-pager`
// executa um programa.
const ESPEC_GIT_GREP = {
  curtas: 'efABCm',
  longas: ['--max-depth', '--threads', '--context', '--after-context', '--before-context', '--max-count'],
  proibidas: [],
  proibidaLonga: (nome) => nome.startsWith('--op'),
  proibidasCurtas: 'O',
  recursivo: (args, dados) => args.some((a, j) => !dados.has(j) && /^--(un|no-in|no-ex)/.test(a)),
};

// Separa padrão (índices em `dados`), caminhos e arquivos de padrões (`-f`).
function classificarBusca(espec, args) {
  const dados = new Set();
  const arquivos = [];
  const pos = [];
  let explicito = espec.semPadrao?.(args) ?? false;
  let soPosicionais = false;
  const proibida = (o) => ({ bloqueio: bloqueio(`opção de busca que executa programas ou grava configuração (${o}).`) });
  for (let j = 0; j < args.length; j++) {
    const a = args[j];
    if (soPosicionais || !ehOpcao(a)) { pos.push(j); continue; }
    if (a === '--') { soPosicionais = true; continue; }
    if (a.startsWith('--')) {
      const nome = a.split('=')[0];
      if (espec.proibidas.includes(nome) || espec.proibidaLonga?.(nome)) return proibida(nome);
      if (!espec.longas.includes(nome)) continue;
      const igual = a.includes('=');
      if (nome === '--regexp') { dados.add(igual ? j : j + 1); explicito = true; }
      if (nome === '--file') { arquivos.push(igual ? a.slice(nome.length + 1) : args[j + 1]); explicito = true; }
      if (!igual) j += 1;
      continue;
    }
    for (let k = 1; k < a.length; k++) {
      const ch = a[k];
      if ((espec.proibidasCurtas ?? '').includes(ch)) return proibida(`-${ch}`);
      if (!espec.curtas.includes(ch)) continue;
      const resto = a.slice(k + 1);
      if (ch === 'e') { dados.add(resto ? j : j + 1); explicito = true; }
      if (ch === 'f') { arquivos.push(resto || args[j + 1]); explicito = true; }
      if (!resto) j += 1;
      break;
    }
  }
  if (!explicito && pos.length) dados.add(pos.shift());
  return {
    dados,
    caminhos: pos.map((j) => args[j]),
    arquivos: arquivos.filter((v) => typeof v === 'string'),
    bloqueio: null,
  };
}

function verificarCaminhosBusca(caminhos, recursivo, dirs, desconhecido, ctx) {
  const raiz = normalizarCaminho(ctx.raiz, '/');
  for (const c of caminhos) {
    if (/^~|[$`]/.test(c) || temSubstituicao(c)) return bloqueio(`caminho de busca calculado em tempo de execução (${c}).`);
    if (desconhecido && !ehAbsoluto(c)) {
      return bloqueio(`diretório de trabalho desconhecido depois de cd; use caminho absoluto (${c}).`);
    }
    const { alternativas, truncada } = expandirChaves(c);
    if (truncada) return bloqueio(`expansão de chaves grande demais (${c}).`);
    for (const alt of alternativas) {
      for (const d of dirs) {
        const alvos = [normalizarCaminho(alt, d)];
        if (GLOB.test(alt)) {
          const achados = expandirGlob(alt, d);
          if (achados === null) return bloqueio(`não foi possível expandir o glob (${alt}).`);
          alvos.push(...achados.map((m) => normalizarCaminho(m, d)));
        }
        for (const n of alvos) {
          if (ehSegredo(n)) return bloqueio(`a missão não lê nem grava arquivos de segredo (${c}).`);
          if (!dentro(n, raiz)) return bloqueio(`a missão não busca fora da raiz do repositório (${c}).`);
          if (recursivo && dentro(raiz, n)) {
            return bloqueio(`busca recursiva na raiz do repositório ou acima dela alcança arquivos de segredo; `
              + `aponte uma subpasta (.worktrees/<x>/, docs/, src/, tests/, .claude/state/) (${c}).`);
          }
        }
      }
    }
  }
  return null;
}

// Busca executada diretamente (não por prefixo desconhecido como `watch`): devolve os índices do padrão
// em `limpas` (`dados`) e o bloqueio, se houver; null quando o comando não é de busca.
function regraBusca(exe, limpas, indice, estado) {
  let espec;
  let inicio;
  let dirs = estado.dirs;
  let desconhecido = estado.desconhecido;
  if (exe === 'git') {
    const g = opcoesGlobaisGit(limpas.slice(indice + 1), estado);
    if (g.bloqueio || limpas[indice + 1 + g.i] !== 'grep') return null;
    espec = ESPEC_GIT_GREP;
    inicio = indice + 2 + g.i;
    ({ dirs, desconhecido } = g);
  } else if (Object.hasOwn(BUSCADORES, exe)) {
    espec = BUSCADORES[exe];
    inicio = indice + 1;
  } else {
    return null;
  }
  const vazio = new Set();
  if (exe === 'rg' && limpas.slice(0, indice).some((p) => /^RIPGREP_CONFIG_PATH=/.test(p))) {
    return { dados: vazio, bloqueio: bloqueio('a missão não troca a configuração do rg (RIPGREP_CONFIG_PATH).') };
  }
  // Comando com algo fora da lista de leitura, ou atribuição/`env`/`export` antes da busca: o padrão
  // não é dado (vale a regra de segredo em todas as palavras); os caminhos continuam verificados.
  const semDado = estado.semPadraoDado
    || limpas.slice(0, indice).some((p) => /^[A-Za-z_][A-Za-z0-9_]*\+?=/.test(p) || ['env', 'export'].includes(nomeExecutavel(p)));
  const args = limpas.slice(inicio);
  const r = classificarBusca(espec, args);
  if (r.bloqueio) return { dados: vazio, bloqueio: r.bloqueio };
  const recursivo = espec.recursivo(args, r.dados);
  const caminhos = [...r.caminhos, ...r.arquivos];
  // Sem caminho: busca recursiva (e o git grep) varre o diretório de trabalho.
  if (r.caminhos.length === 0 && (recursivo || exe === 'git')) caminhos.push('.');
  return {
    dados: semDado ? vazio : new Set([...r.dados].map((j) => j + inicio)),
    bloqueio: verificarCaminhosBusca(caminhos, recursivo, dirs, desconhecido, estado.ctx),
  };
}

// ---------- Bash: raiz como argumento e caminhos fora da raiz ----------

// C4b: a raiz (ou `.` resolvendo para ela, ou um ancestral) como argumento faz um leitor recursivo
// (`tar -cf - .`, `zip -r`, `diff -r`, `find`) alcançar `.env`. Só estes programas a recebem; a busca tem
// regra própria.
const ACEITAM_RAIZ = new Set(['git', 'ls', 'test', '[', '[[', 'dotnet', 'cd', 'pushd']);
function regraRaizComoArgumento(exe, limpas, indice, dados, padroes, estado) {
  if (ACEITAM_RAIZ.has(exe) || Object.hasOwn(BUSCADORES, exe)) return null;
  const raiz = normalizarCaminho(estado.ctx.raiz, '/');
  for (let k = indice + 1; k < limpas.length; k++) {
    if (dados.has(k) || padroes.has(k)) continue;
    let w = limpas[k];
    if (ehOpcao(w)) {
      if (!w.includes('=')) continue;
      w = w.slice(w.indexOf('=') + 1);
    }
    if (w === '' || /\s|[$`*?[{]|:\/\//.test(w)) continue;
    const expandido = expandirTil(w);
    if (expandido === null) continue;
    for (const d of estado.dirs) {
      if (dentro(raiz, normalizarCaminho(expandido, d))) {
        return bloqueio(`a raiz do repositório (ou acima dela) como argumento de ${exe} alcança arquivos de segredo (${limpas[k]}); `
          + 'aponte uma subpasta.');
      }
    }
  }
  return null;
}

// C5: subagente da esteira não passa caminho fora da raiz (salvo a lista permitida) em nenhuma palavra.
function regraForaDaRaiz(palavras, estado) {
  for (let w of palavras) {
    if (typeof w !== 'string' || w === '' || /\s/.test(w) || /:\/\//.test(w)) continue;
    if (ehOpcao(w)) {
      if (!w.includes('=')) continue;
      w = w.slice(w.indexOf('=') + 1);
    }
    const expandido = expandirTil(w);
    if (expandido === null) return bloqueio(`subagente da esteira não usa caminho de outro usuário (${w}).`);
    for (const d of estado.dirs) {
      if (!caminhoPermitidoSubagente(normalizarCaminho(expandido, d), estado.ctx.raiz)) {
        return bloqueio(`subagente da esteira não usa caminho fora da raiz do repositório (${w}).`);
      }
    }
  }
  return null;
}

// ---------- Bash: programas proibidos ----------

const EXECUTORES_STRING = new Set(['tmux', 'screen', 'ssh']);
// Clientes de rede: o token sai ou a API REST faz merge/push sem passar pelo MCP.
const CLIENTES_REDE = new Set(['curl', 'wget', 'nc', 'ncat', 'netcat', 'socat', 'telnet', 'http', 'https', 'httpie', 'xh',
  'aria2c', 'ftp', 'sftp', 'scp']);

function regraProgramaProibido(nome, depois) {
  if (EXECUTORES_STRING.has(nome)) return bloqueio(`${nome} executa comandos em outro shell; não é usado na missão.`);
  if (CLIENTES_REDE.has(nome)) return bloqueio(`a missão não usa clientes de rede (${nome}); GitHub só pelo MCP.`);
  if (nome === 'security') return bloqueio('a missão não lê o chaveiro do sistema (security).');
  if (nome.startsWith('git-credential')) return bloqueio(`a missão não lê credenciais do git (${nome}).`);
  // rsync com máquina remota (`host:caminho`, `user@host:x`, `rsync://`); local continua permitido.
  if (nome === 'rsync' && depois.some((a) => !ehOpcao(a) && (/^rsync:\/\//i.test(a) || /^[^/\\]+:/.test(a))
    && !/^[a-zA-Z]:[\\/]/.test(a))) {
    return bloqueio('a missão não usa rsync com máquina remota.');
  }
  return null;
}

function regraMissaoState(exe, args, palavras, estado) {
  if (!estado.agente) return null;
  if (palavras.some((p) => /missao\.json/i.test(p))) return bloqueio(MOTIVO_VIGIA);
  if (exe !== 'node' || !args.some((a) => /missao-state/i.test(a))) return null;
  let k = 0;
  while (ehOpcao(args[k])) {
    if (/^(-e|-p|--eval|--print|-r|--require|--import|--loader|--experimental-loader)(=|$)/.test(args[k])) return bloqueio(MOTIVO_VIGIA);
    k += 1;
  }
  const script = String(args[k] ?? '').replace(/\\/g, '/');
  if (!/missao-state\.mjs$/i.test(script) || SUBCOMANDOS_DO_VIGIA.has(args[k + 1])) return bloqueio(MOTIVO_VIGIA);
  return null;
}

function avaliarComando(palavras, estado, nivel) {
  // Redirecionamentos: o alvo de escrita é verificado; os demais saem da lista de argumentos.
  const limpas = [];
  const origem = []; // índice de cada palavra de `limpas` em `palavras`
  const redirecionados = [];
  const lidos = []; // alvos de `<` (heredoc e here-string ficam de fora: são dado)
  for (let k = 0; k < palavras.length; k++) {
    const w = palavras[k];
    if (REDIR_ESCRITA.test(w)) { if (k + 1 < palavras.length) redirecionados.push(palavras[k + 1]); k += 1; }
    else if (REDIR_LEITURA.test(w)) { if (/^\d*<$/.test(w) && k + 1 < palavras.length) lidos.push(palavras[k + 1]); k += 1; }
    else if (!REDIR_DUPLICACAO.test(w)) { limpas.push(w); origem.push(k); }
  }
  const { exe, args, textoInterno, indice } = separarExecutavel(limpas);
  // Busca (grep, rg, git grep...): o padrão é dado e fica fora das regras de palavra abaixo.
  const busca = textoInterno === undefined ? regraBusca(exe, limpas, indice, estado) : null;
  const padroes = busca?.dados ?? new Set();
  const padroesOrigem = new Set([...padroes].map((j) => origem[j]));
  // `git ls-files` só lista nomes do índice, sem ler conteúdo: pathspec com glob (`'*bin/*'`) fica fora da regra
  // de glob de segredo. Nome literal de segredo continua barrado, e opções que leem arquivo (`-X`,
  // `--exclude-from`) e seus valores seguem a regra normal.
  const listagem = new Set();
  if (textoInterno === undefined && exe === 'git') {
    const g = opcoesGlobaisGit(args, estado);
    if (!g.bloqueio && args[g.i] === 'ls-files') {
      for (let j = g.i + 1; j < args.length; j++) {
        const anterior = args[j - 1];
        if (ehOpcao(args[j]) || anterior === '-X' || anterior === '--exclude-from') continue;
        listagem.add(origem[indice + 1 + j]);
      }
    }
  }

  for (let k = 0; k < palavras.length; k++) {
    if (padroesOrigem.has(k)) continue;
    const p = palavras[k];
    const depoisDoIgual = p.includes('=') ? p.slice(p.indexOf('=') + 1) : null;
    const comoGlob = !listagem.has(k) && (GLOB.test(p) || /\{.*\}/.test(p));
    if (ehSegredo(p) || (depoisDoIgual && ehSegredo(depoisDoIgual)) || (comoGlob && !/\s/.test(p) && globSuspeito(p))
      || (!listagem.has(k) && globPodeCasarSegredo(p, estado))) {
      return bloqueio(`a missão não lê nem grava arquivos de segredo (${p}).`);
    }
    if (/^GIT_CONFIG(_[A-Za-z0-9_]*)?=/.test(p)) return bloqueio(MOTIVO_GIT_CONFIG);
  }
  // GREP_OPTIONS (grep BSD) injeta opções, como `-e x`, e transforma o padrão em arquivo lido.
  if (palavras.some((p) => p.includes('GREP_OPTIONS'))) {
    return bloqueio('a missão não usa GREP_OPTIONS (muda o papel dos argumentos do grep).');
  }

  // `echo` literal como primeira palavra (sem prefixo, caminho nem atribuição) só imprime: os argumentos são
  // texto, não comando (a regra de segredo acima e as substituições `$(…)`, já segmentadas, continuam
  // valendo). `printf` fica de fora: no zsh, `%d` avalia o argumento como aritmética e pode executar código.
  if (textoInterno === undefined && indice === 0 && limpas[0] === 'echo') {
    for (let k = indice + 1; k < limpas.length; k++) padroes.add(k);
  }

  const r0 = verificarAlvos(redirecionados, 'destino', estado.dirs, estado);
  if (r0) return r0;

  if (palavras.some((p) => p.includes("$'"))) return bloqueio("aspas $'…' com escapes não são analisadas.");
  if (textoInterno !== undefined) return avaliarTexto(textoInterno, estado, nivel + 1);
  const bruto = limpas[indice] ?? '';
  if (bruto.startsWith('$') || bruto.startsWith('`')) {
    return bloqueio(`executável calculado em tempo de execução (${bruto}).`);
  }
  // Expansão, glob ou chaves no executável (ou no caminho dele) mudam o programa: `g?t`, `gi${x}`, `/usr/bin/g[i]t`.
  if (bruto !== '[' && bruto !== '[[' && /[$`*?[{]/.test(bruto)) {
    return bloqueio(`executável com expansão, glob ou chaves (${bruto}); escreva o nome literal.`);
  }
  if (exe === 'gh') return bloqueio(MOTIVO_GH);
  if (busca?.bloqueio) return busca.bloqueio;

  // Prefixos não listados (watch, setsid, stdbuf...): falha fechada procurando git, gh e shells
  // em qualquer posição, e avaliando como comando toda palavra com `git `/`gh ` no início ou depois de separador.
  let temGit = false;
  for (let k = 0; k < limpas.length; k++) {
    if (padroes.has(k)) continue;
    const nome = nomeExecutavel(limpas[k]);
    if (nome === 'git') temGit = true;
    if (k === indice) continue;
    if (nome === 'gh' && SUBCOMANDOS_GH.has(limpas[k + 1])) return bloqueio(MOTIVO_GH);
    if (nome === 'git') {
      const r = regraGit(limpas.slice(k + 1), estado);
      if (r) return r;
    }
  }
  for (let k = 0; k < limpas.length; k++) {
    if (padroes.has(k) || !SHELLS.includes(nomeExecutavel(limpas[k]))) continue;
    const r = regraShell(nomeExecutavel(limpas[k]), limpas.slice(k + 1), estado, nivel);
    if (r) return r;
  }
  // Mensagem de commit/tag/merge (`-m`, `--message`, `-F`, `--file`) é dado, mas só quando o próprio
  // executável é o git (sem shell no meio; `watch git … -m "…"` junta tudo num `sh -c`).
  const dados = new Set();
  if (exe === 'git') {
    limpas.forEach((w, k) => { if (['-m', '--message', '-F', '--file'].includes(w)) dados.add(k + 1); });
  }
  // C4a: substituição de comando (`$(…)`, crase) em argumento produz um caminho só em tempo de execução
  // (`cat $(echo .en)v`). Ficam de fora a mensagem do git (`-m`/`-F`), o padrão de busca e `$((…))`.
  for (let k = 0; k < limpas.length; k++) {
    if (k === indice || dados.has(k) || padroes.has(k)) continue;
    if (/\$\((?!\()|`/.test(limpas[k])) {
      return bloqueio(`substituição de comando em argumento (${limpas[k]}); escreva o caminho literal.`);
    }
  }
  for (const w of lidos) {
    if (/\$\(|`/.test(w)) return bloqueio(`substituição de comando em redirecionamento (${w}).`);
  }
  const rRaiz = regraRaizComoArgumento(exe, limpas, indice, dados, padroes, estado);
  if (rRaiz) return rRaiz;
  if (estado.esteira) {
    const rFora = regraForaDaRaiz([...limpas.filter((_, k) => !dados.has(k) && !padroes.has(k)), ...redirecionados, ...lidos], estado);
    if (rFora) return rFora;
  }
  // Qualquer argumento pode ser reinterpretado por um shell (watch, setsid, ssh...): toda palavra com
  // espaço ou metacaractere é segmentada e avaliada (recursivo, com limite de profundidade). O padrão
  // de uma busca executada diretamente é dado (substituições `$(...)` nele já foram segmentadas).
  for (let k = 0; k < limpas.length; k++) {
    if (dados.has(k) || padroes.has(k) || !/[\s;&|(){}<>$`]/.test(limpas[k])) continue;
    const r = avaliarTexto(limpas[k], estado, nivel + 1, limpas[k]);
    if (r.bloquear) return r;
  }
  if (temGit && palavras.some((p) => /^(GIT_DIR|GIT_WORK_TREE|GIT_INDEX_FILE|GIT_COMMON_DIR)=/.test(p))) {
    return bloqueio('a missão não troca o repositório nem a árvore do git por variável de ambiente.');
  }
  // zsh: opções e módulos do shell mudam como a linha é interpretada (qualificadores de glob, `=(…)`...);
  // o array `options` também (`options[x]=on`, `options+=(x on)`).
  for (let k = 0; k < limpas.length; k++) {
    if (padroes.has(k)) continue;
    if (/^options(\[|\+?=)/.test(limpas[k])) return bloqueio('a missão não muda opções do shell (array options).');
    const nome = nomeExecutavel(limpas[k]);
    if (['setopt', 'unsetopt', 'emulate', 'zmodload', 'alias', 'unalias'].includes(nome)) {
      return bloqueio(`a missão não muda opções nem módulos do shell (${nome}).`);
    }
    if (nome === 'set' && limpas.slice(k + 1).some((a) => /^[-+][A-Za-z]*o/.test(a))) {
      return bloqueio('a missão não muda opções do shell (set -o/+o).');
    }
  }
  // Nome de variável calculado (`export ${X}GER=sh`) pode montar GIT_PAGER, GREP_OPTIONS...
  if (['export', 'declare', 'typeset', 'readonly', 'local'].includes(exe) && args.some((a) => /[$`]/.test(a))) {
    return bloqueio(`a missão não define variável com nome ou valor calculado em tempo de execução (${exe}).`);
  }
  // Programas que a missão não usa, em qualquer posição: executores de string, rede e credenciais.
  for (let k = 0; k < limpas.length; k++) {
    if (padroes.has(k)) continue;
    const r = regraProgramaProibido(nomeExecutavel(limpas[k]), limpas.slice(k + 1));
    if (r) return r;
  }
  // Programas que o git executa: diff externo, pager, ssh, askpass e editor.
  const progGit = palavras.find((p, k) => !padroesOrigem.has(k)
    && /^(GIT_EXTERNAL_DIFF|GIT_PAGER|PAGER|GIT_SSH_COMMAND|GIT_SSH|GIT_ASKPASS|GIT_EDITOR|GIT_DIR|GIT_WORK_TREE|GIT_COMMON_DIR|GIT_INDEX_FILE)(\+?=|$)/.test(p));
  if (progGit) return bloqueio(`a missão não troca programas executados pelo git (${progGit.split('=')[0]}).`);
  if (temGit && palavras.some((p) => /^(GIT_EDITOR|EDITOR|VISUAL)=/.test(p))) {
    return bloqueio('a missão não troca o editor do git (GIT_EDITOR, EDITOR, VISUAL).');
  }
  if (exe === 'eval') return avaliarTexto(args.join(' '), estado, nivel + 1);
  if (exe === 'xargs') {
    let k = 0;
    while (ehOpcao(args[k])) k += /^-[InLPdEsa]$/.test(args[k]) ? 2 : 1;
    if (k < args.length) {
      const r = avaliarComando(args.slice(k), estado, nivel + 1);
      if (r.bloquear) return r;
    }
  }
  if (exe === 'find') {
    for (let k = 0; k < args.length; k++) {
      if (!['-exec', '-execdir', '-ok', '-okdir'].includes(args[k])) continue;
      let f = k + 1;
      while (f < args.length && args[f] !== ';' && args[f] !== '+') f += 1;
      const r = avaliarComando(args.slice(k + 1, f), estado, nivel + 1);
      if (r.bloquear) return r;
      k = f;
    }
  }

  // cd: tratamento conservador; todos os diretórios possíveis continuam valendo.
  if (exe === 'cd' || exe === 'pushd') {
    const alvo = posicionais(args)[0];
    if (alvo === undefined || /[$`~]/.test(alvo) || alvo === '-') {
      if (alvo !== '-') estado.desconhecido = true;
    } else {
      estado.dirs = [...new Set([...estado.dirs, ...estado.dirs.map((d) => normalizarCaminho(alvo, d))])];
    }
    return LIBERA;
  }

  const { destino, remocao } = alvosDeEscrita(exe, args);
  const r1 = verificarAlvos(destino, 'destino', estado.dirs, estado)
    ?? verificarAlvos(remocao, 'remocao', estado.dirs, estado);
  if (r1) return r1;
  if (exe === 'rm') {
    const r = regraRmRecursivo(args, estado.dirs, estado);
    if (r) return r;
  }
  if (exe === 'ln') {
    const r = regraLn(args, estado.dirs, estado);
    if (r) return r;
  }
  if (exe === 'git') {
    const r = regraGit(args, estado);
    if (r) return r;
  }
  return regraMissaoState(exe, args, palavras, estado) ?? LIBERA;
}

// Shell em qualquer posição: com `-c <string>`, a string é avaliada; sem `-c` e sem arquivo de script,
// lê da entrada padrão e bloqueia.
function regraShell(nome, args, estado, nivel) {
  const opcoes = opcoesAntesDeFim(args).filter((o) => !o.startsWith('--'));
  const script = posicionais(args)[0];
  if (opcoes.some((o) => o.includes('c'))) {
    if (script === undefined) return bloqueio(`${nome} -c sem comando.`);
    const r = avaliarTexto(script, estado, nivel + 1);
    return r.bloquear ? r : null;
  }
  if (script === undefined || opcoes.some((o) => o.includes('s'))) {
    return bloqueio(`${nome} lendo comandos da entrada padrão não é analisado.`);
  }
  return null;
}

// `origem`: a palavra que está sendo reavaliada; um comando que é só ela mesma não traz nada novo
// (ex.: `"$(date)"`, cuja substituição já foi avaliada) e é pulado.
// zsh: qualificador de glob (`*(e:'cmd':)`, `a(#qe:…:)`, `a^(…)`, `a~(…)`) e `=(…)` executam código sem parecer
// comando. Fora de aspas, `(` colado a um caractere que não seja espaço nem operador falha fechado; só
// `$(`, `<(` e `>(` são aceitos (o analisador os trata como substituição).
// Corpo de heredoc é dado (o shell não aplica glob nele) e fica de fora; com delimitador sem aspas e `$(`
// ou crase no corpo, o corpo também é varrido (falha fechada).
export function temQualificadorZsh(texto) {
  let pendentes = [];
  for (let i = 0; i < texto.length; i++) {
    const ch = texto[i];
    if (ch === '\\') { i += 1; continue; }
    // Comentário (`#` no início de palavra) vai até o fim da linha: um `<<` nele não abre heredoc.
    if (ch === '#' && (i === 0 || /[\s;&|()]/.test(texto[i - 1]))) {
      const e = texto.indexOf('\n', i);
      if (e < 0) break;
      i = e - 1;
      continue;
    }
    if (ch === '<' && texto[i + 1] === '<' && texto[i + 2] !== '<') {
      let j = i + 2;
      const tabs = texto[j] === '-';
      if (tabs) j += 1;
      while (texto[j] === ' ' || texto[j] === '\t') j += 1;
      const ini = j;
      while (j < texto.length && !/[\s;&|()<>]/.test(texto[j])) j += 1;
      const bruto = texto.slice(ini, j);
      const delimitador = bruto.replace(/["'\\]/g, '');
      // Delimitador com aspas ou barra seguidas de espaço (`<<'E X'`, `<<E\ X`) não é modelado: falha fechada.
      const impar = (c) => (bruto.split(c).length - 1) % 2 === 1;
      if (delimitador === '' || /[$`]/.test(delimitador) || impar("'") || impar('"') || bruto.endsWith('\\')) return true;
      pendentes.push({ delimitador, citado: bruto !== delimitador, tabs });
      i = j - 1;
      continue;
    }
    if (ch === '\n' && pendentes.length) {
      let k = i + 1;
      for (const h of pendentes) {
        let corpo = '';
        while (k < texto.length) {
          let e = texto.indexOf('\n', k);
          if (e < 0) e = texto.length;
          const linha = texto.slice(k, e);
          k = e + 1;
          if ((h.tabs ? linha.replace(/^\t+/, '') : linha) === h.delimitador) break;
          corpo += `${linha}\n`;
        }
        if (!h.citado && /\$\(|`/.test(corpo) && temQualificadorZsh(corpo)) return true;
      }
      pendentes = [];
      i = k - 1;
      continue;
    }
    if (ch === "'" || (ch === '$' && texto[i + 1] === "'")) {
      if (ch === '$') i += 1;
      let j = i + 1;
      while (j < texto.length && texto[j] !== "'") j += ch === '$' && texto[j] === '\\' ? 2 : 1;
      i = j;
      continue;
    }
    if (ch === '"') {
      let j = i + 1;
      while (j < texto.length && texto[j] !== '"') j += texto[j] === '\\' ? 2 : 1;
      // Com `$(` ou crase dentro, o conteúdo tem partes sem aspas: segue a varredura (falha fechada).
      if (/\$\(|`/.test(texto.slice(i + 1, j))) continue;
      i = j;
      continue;
    }
    if (ch === '(' && i > 0 && !/[\s;&|()<>$`]/.test(texto[i - 1])) return true;
  }
  return false;
}

function avaliarTexto(texto, estado, nivel, origem) {
  if (nivel > MAX_ANINHAMENTO) return bloqueio('comando aninhado demais para a análise.');
  // Em `((…))`, `$((…))` e `$[…]`, `<<` é deslocamento de bits, não heredoc: o analisador trataria as linhas
  // seguintes como corpo (dado) e elas executariam sem análise.
  if (/\(\(|\$\[/.test(texto) && /<<(?!<)/.test(texto)) {
    return bloqueio('aritmética `((…))` ou `$[…]` junto com `<<` não é analisada; separe os comandos.');
  }
  if (temQualificadorZsh(texto)) {
    return bloqueio('qualificador de glob ou `=(…)` do zsh executa código; não use `*(`, `?(`, `[…](` nem `=(` fora de aspas.');
  }
  const segmentos = segmentar(texto);
  // Vale também na reavaliação de palavra solta: é o texto que um shell interno (watch, flock -c, git rebase -x...)
  // vai expandir. Falso positivo aceito: `echo '$x'`, `watch 'echo $HOME'`, `awk '{print $1}'`.
  if (segmentos.expansao) {
    return bloqueio('expansão de parâmetro ($x, ${…}, $1, $?...) muda o comando em tempo de execução; '
      + 'escreva o valor literal ou use aspas simples.');
  }
  for (const palavras of segmentos) {
    if (origem !== undefined && palavras.length === 1 && palavras[0] === origem) continue;
    const r = avaliarComando(palavras, estado, nivel);
    if (r.bloquear) return r;
  }
  return LIBERA;
}

// O padrão de busca só é dado quando o comando inteiro (todos os segmentos, inclusive o conteúdo de
// substituições, que `segmentar` já separa) é feito só de executáveis desta lista, sem atribuições e sem
// palavras de controle do shell. Qualquer outra coisa (`eval`, `export`, laços, `read`, `setopt`, `:`...)
// pode montar `GREP_OPTIONS` ou mudar o papel dos argumentos: vale a regra de segredo em todas as palavras.
const SO_LEITURA = new Set(['grep', 'egrep', 'fgrep', 'rg', 'ugrep', 'cat', 'head', 'tail', 'wc', 'sort', 'uniq',
  'cut', 'tr', 'test', '[', 'true', 'git']);
const GIT_SO_LEITURA = new Set(['grep', 'diff', 'log', 'show', 'status', 'rev-parse', 'ls-files']);
export function comandoSoDeLeitura(texto) {
  for (const palavras of segmentar(texto)) {
    const primeira = palavras[0] ?? '';
    if (/^[$`]/.test(primeira) || ATRIBUICAO.test(primeira)) return false;
    const exe = nomeExecutavel(primeira);
    if (!SO_LEITURA.has(exe)) return false;
    if (exe === 'git') {
      const args = palavras.slice(1);
      const g = opcoesGlobaisGit(args, { dirs: ['/'], desconhecido: false });
      if (g.bloqueio || !GIT_SO_LEITURA.has(args[g.i])) return false;
    }
  }
  return true;
}
const ATRIBUICAO = /^[A-Za-z_][A-Za-z0-9_]*(\[[^\]]*\])?\+?=/;

function decidirBash(entrada, evento, missao, ctx) {
  const comando = entrada.command;
  if (typeof comando !== 'string' || comando === '') return LIBERA;
  const cwd = normalizarCaminho(evento.cwd ?? ctx.raiz, ctx.raiz);
  const estado = {
    ctx,
    issue: missao.issue,
    agente: typeof evento.agent_id === 'string' && evento.agent_id !== '',
    dirs: [cwd],
    desconhecido: false,
    semPadraoDado: !comandoSoDeLeitura(comando),
    esteira: daEsteira(evento),
  };
  return avaliarTexto(comando, estado, 0);
}

// ---------- Entrada do hook ----------

function ehScriptPrincipal() {
  if (!process.argv[1]) return false;
  const normalizar = (c) => {
    const real = realpathSync.native(c);
    return process.platform === 'win32' ? real.toLowerCase() : real;
  };
  return normalizar(process.argv[1]) === normalizar(fileURLToPath(import.meta.url));
}

function bloquearInterno(e) {
  const dica = `Se o estado estiver corrompido, o Lucas pode removê-lo com: rm ${arquivoEstado()}`;
  console.error(`${PREFIXO}erro interno da guarda (${e.message}). ${dica} ${SUFIXO}`);
  process.exit(2);
}

function executarHook() {
  let evento;
  try {
    evento = JSON.parse(readFileSync(0, 'utf8'));
    const ctx = { raiz: process.env.CLAUDE_PROJECT_DIR ?? evento.cwd };
    const resultado = decidir(evento, ler(), ctx);
    if (resultado.bloquear) {
      console.error(resultado.motivo);
      process.exit(2);
    }
  } catch (e) {
    if (existsSync(arquivoEstado()) || daEsteira(evento)) bloquearInterno(e);
  }
}

let principal = false;
try {
  principal = ehScriptPrincipal();
} catch (e) {
  // Não dá para saber se somos o script principal: com missão presente, falha fechada.
  if (existsSync(arquivoEstado())) bloquearInterno(e);
}
if (principal) executarHook();
