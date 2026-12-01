// Guarda da esteira: hook PreToolUse. Lê o evento no stdin; código 2 bloqueia, 0 libera.
// Fora de missão libera tudo. Com missão ativa, erro interno bloqueia (falha fechada).
import { existsSync, readFileSync, realpathSync } from 'node:fs';
import { posix } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ler, arquivoEstado } from './missao-state.mjs';

// Riscos residuais conhecidos (aceitos nesta versão):
// - Links simbólicos não são resolvidos em Write/Edit (só normalização lexical).
// - Grep sem filtro sobre a raiz pode alcançar `.env` se a busca incluir arquivos ocultos.
// - `?` e classes de caracteres em globs (`*.?em`, `.?nv*`, `.e[a-z]v`) ainda contornam o filtro do Grep.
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
  return [...pastas, nome].some((p) => p === 'credenciais' || p === 'secrets');
}

export function ehProtegido(caminhoNormalizado) {
  const c = `${caminhoNormalizado.toLowerCase()}/`;
  if (COM_UNIDADE.test(c) && /\/[^/]*~\d/.test(c)) return true; // nome curto 8.3: falha fechada
  return /\/\.claude\/(?!state\/)/.test(c) || c.includes('/.github/workflows/');
}

// ---------- Decisão ----------

const FERRAMENTAS_ESCRITA = new Set(['Write', 'Edit', 'MultiEdit', 'NotebookEdit']);

function decidirEscrita(entrada, evento, ctx) {
  const alvo = entrada.file_path ?? entrada.notebook_path;
  if (typeof alvo !== 'string' || alvo === '') return LIBERA;
  const absoluto = normalizarCaminho(alvo, evento.cwd ?? ctx.raiz);
  if (ehSegredo(alvo) || ehSegredo(absoluto)) return bloqueio(`a missão não grava em arquivos de segredo (${alvo}).`);
  if (!dentro(absoluto, ctx.raiz)) return bloqueio(`a missão não grava fora da raiz do repositório (${alvo}).`);
  if (ehProtegido(absoluto)) return bloqueio('a missão não altera .claude/ nem .github/workflows/.');
  return LIBERA;
}

// Expande chaves de um nível (repetido para várias chaves): "*.{cs,key}" -> "*.cs", "*.key".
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
    alternativas = proxima.slice(0, 64);
    if (!mudou) break;
  }
  return alternativas;
}

// Globs podem esconder o nome ("*.{pem,key}", ".e[n]v*"): expande, tira `[ ] ? *` e aplica a regra de segredo.
function globSuspeito(texto) {
  return expandirChaves(texto).some((alt) => {
    const limpo = alt.replace(/[[\]?*]/g, '');
    const nome = limpo.replace(/\\/g, '/').split('/').pop().toLowerCase();
    return ehSegredo(alt) || ehSegredo(limpo) || nome.startsWith('secret');
  });
}

function decidirLeitura(ferramenta, entrada, evento, ctx) {
  const cwd = evento.cwd ?? ctx.raiz;
  const texto = (v) => (typeof v === 'string' && v !== '' ? v : null);
  let achado;
  if (ferramenta === 'Read') {
    const f = texto(entrada.file_path);
    if (f && (ehSegredo(f) || ehSegredo(normalizarCaminho(f, cwd)))) achado = f;
  } else {
    const candidatos = ferramenta === 'Grep'
      ? [entrada.path, entrada.glob]
      : [entrada.path, entrada.glob, entrada.pattern];
    const caminhoBusca = texto(entrada.path);
    if (caminhoBusca && !dentro(normalizarCaminho(caminhoBusca, cwd), ctx.raiz)) {
      return bloqueio(`a missão não busca fora da raiz do repositório (${caminhoBusca}).`);
    }
    achado = candidatos.map(texto).find((c) => c && (ehSegredo(c) || globSuspeito(c)));
    if (!achado) {
      const p = texto(ferramenta === 'Grep' ? entrada.pattern : null);
      if (p && ehSegredo(p)) achado = p; // regex de conteúdo: só o casamento literal
    }
  }
  return achado ? bloqueio(`a missão não lê arquivos de segredo (${achado}).`) : LIBERA;
}

export function decidir(evento, missao, ctx) {
  if (missao === null) return LIBERA;
  const ferramenta = evento.tool_name;
  const entrada = evento.tool_input ?? {};
  if (ferramenta === 'Read' || ferramenta === 'Grep' || ferramenta === 'Glob') {
    return decidirLeitura(ferramenta, entrada, evento, ctx);
  }
  if (FERRAMENTAS_ESCRITA.has(ferramenta)) return decidirEscrita(entrada, evento, ctx);
  if (ferramenta === 'Bash') return LIBERA; // regras na tarefa 4
  if (typeof ferramenta === 'string' && ferramenta.startsWith('mcp__github__')) return LIBERA; // regras na tarefa 5
  return LIBERA;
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
  try {
    const evento = JSON.parse(readFileSync(0, 'utf8'));
    const ctx = { raiz: process.env.CLAUDE_PROJECT_DIR ?? evento.cwd };
    const resultado = decidir(evento, ler(), ctx);
    if (resultado.bloquear) {
      console.error(resultado.motivo);
      process.exit(2);
    }
  } catch (e) {
    if (existsSync(arquivoEstado())) bloquearInterno(e);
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
