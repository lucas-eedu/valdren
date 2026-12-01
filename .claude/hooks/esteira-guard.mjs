// Guarda da esteira: hook PreToolUse. Lê o evento no stdin; código 2 bloqueia, 0 libera.
// Fora de missão libera tudo. Com missão ativa, erro interno bloqueia (falha fechada).
import { existsSync, readFileSync, realpathSync } from 'node:fs';
import { posix } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ler, arquivoEstado } from './missao-state.mjs';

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
  const contextoWindows = process.platform === 'win32' || /^[a-zA-Z]:([\\/]|$)/.test(String(cwd ?? ''));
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
  const partes = String(caminho).replace(/\\/g, '/').split('/').filter(Boolean);
  if (partes.length === 0) return false;
  const nome = partes[partes.length - 1].toLowerCase();
  const pastas = partes.slice(0, -1).map((p) => p.toLowerCase());
  if (/^\.env([.*?[]|$)/.test(nome)) return true;
  if (/\.(pem|key|pfx)$/.test(nome)) return true;
  if (nome.startsWith('secrets')) return true;
  return [...pastas, nome].some((p) => p === 'credenciais' || p === 'secrets');
}

export function ehProtegido(caminhoNormalizado) {
  const c = `${caminhoNormalizado.toLowerCase()}/`;
  return /\/\.claude\/(?!state\/)/.test(c) || c.includes('/.github/workflows/');
}

// ---------- Decisão ----------

const FERRAMENTAS_ESCRITA = new Set(['Write', 'Edit', 'MultiEdit', 'NotebookEdit']);

function decidirEscrita(entrada, evento, ctx) {
  const alvo = entrada.file_path ?? entrada.notebook_path;
  if (typeof alvo !== 'string' || alvo === '') return LIBERA;
  if (ehSegredo(alvo)) return bloqueio(`a missão não grava em arquivos de segredo (${alvo}).`);
  const absoluto = normalizarCaminho(alvo, evento.cwd ?? ctx.raiz);
  if (!dentro(absoluto, ctx.raiz)) return bloqueio(`a missão não grava fora da raiz do repositório (${alvo}).`);
  if (ehProtegido(absoluto)) return bloqueio('a missão não altera .claude/ nem .github/workflows/.');
  return LIBERA;
}

function decidirLeitura(ferramenta, entrada) {
  const candidatos = ferramenta === 'Read'
    ? [entrada.file_path]
    : [entrada.path, entrada.pattern, entrada.glob];
  const segredo = candidatos.find((c) => typeof c === 'string' && ehSegredo(c));
  return segredo === undefined ? LIBERA : bloqueio(`a missão não lê arquivos de segredo (${segredo}).`);
}

export function decidir(evento, missao, ctx) {
  if (missao === null) return LIBERA;
  const ferramenta = evento.tool_name;
  const entrada = evento.tool_input ?? {};
  if (ferramenta === 'Read' || ferramenta === 'Grep' || ferramenta === 'Glob') {
    return decidirLeitura(ferramenta, entrada);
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
