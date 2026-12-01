// Estado da missão da esteira: arquivo JSON com a missão ativa, mais uma CLI.
import { readFileSync, writeFileSync, renameSync, mkdirSync, rmSync, realpathSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { totalmem } from 'node:os';

export const DURACAO_MS = 2 * 60 * 60 * 1000;

const aqui = dirname(fileURLToPath(import.meta.url));

// Lida a cada chamada, para que os testes possam trocar a variável.
export function arquivoEstado() {
  return process.env.MISSAO_STATE_FILE || join(aqui, '..', 'state', 'missao.json');
}

function gravar(missao) {
  const arquivo = arquivoEstado();
  mkdirSync(dirname(arquivo), { recursive: true });
  const temporario = `${arquivo}.${process.pid}.tmp`;
  writeFileSync(temporario, JSON.stringify(missao, null, 2));
  renameSync(temporario, arquivo);
  return missao;
}

export function ler(agora = new Date()) {
  let texto;
  try {
    texto = readFileSync(arquivoEstado(), 'utf8');
  } catch (e) {
    if (e.code === 'ENOENT') return null;
    throw e;
  }
  let missao;
  try {
    missao = JSON.parse(texto);
  } catch (e) {
    throw new Error(`Arquivo de estado da missão inválido: ${e.message}`);
  }
  if (!missao || typeof missao !== 'object' || Number.isNaN(Date.parse(missao.expiraEm))) {
    throw new Error('Arquivo de estado da missão inválido: formato inesperado');
  }
  if (Date.parse(missao.expiraEm) <= agora.getTime()) return null;
  return missao;
}

function exigirMissao(agora = new Date()) {
  const missao = ler(agora);
  if (!missao) throw new Error('Não há missão ativa');
  return missao;
}

export function ativar({ issue, agora = new Date() }) {
  if (!Number.isInteger(issue) || issue <= 0) {
    throw new Error('A issue deve ser um inteiro positivo');
  }
  if (ler(agora)) throw new Error('Já existe uma missão ativa');
  return gravar({
    issue,
    ativadaEm: agora.toISOString(),
    expiraEm: new Date(agora.getTime() + DURACAO_MS).toISOString(),
    prs: [],
    shaAprovado: null,
  });
}

export function desativar() {
  rmSync(arquivoEstado(), { force: true });
}

export function renovar({ agora = new Date() } = {}) {
  const missao = exigirMissao(agora);
  missao.expiraEm = new Date(agora.getTime() + DURACAO_MS).toISOString();
  return gravar(missao);
}

export function registrarPR({ numero, base }) {
  if (base !== 'develop') throw new Error('Só PRs com base develop são aceitos');
  if (!Number.isInteger(numero) || numero <= 0) {
    throw new Error('O número do PR deve ser um inteiro positivo');
  }
  const missao = exigirMissao();
  if (!missao.prs.some((pr) => pr.numero === numero)) {
    missao.prs.push({ numero, base: 'develop' });
  }
  return gravar(missao);
}

export function aprovarSha({ sha }) {
  if (typeof sha !== 'string' || !/^[0-9a-f]{40}$/.test(sha)) {
    throw new Error('O SHA deve ter 40 caracteres hexadecimais minúsculos');
  }
  const missao = exigirMissao();
  missao.shaAprovado = sha;
  return gravar(missao);
}

export function limitePesados(memoriaBytes = totalmem()) {
  return memoriaBytes <= 8 * 1024 ** 3 ? 1 : 2;
}

function inteiro(texto) {
  return /^\d+$/.test(texto ?? '') ? Number(texto) : NaN;
}

function executarCli([comando, arg]) {
  switch (comando) {
    case 'ativar': return ativar({ issue: inteiro(arg) });
    case 'desativar': desativar(); return null;
    case 'status': return { missao: ler(), limitePesados: limitePesados() };
    case 'renovar': return renovar({});
    case 'registrar-pr': return registrarPR({ numero: inteiro(arg), base: 'develop' });
    case 'aprovar-sha': return aprovarSha({ sha: arg });
    default:
      throw new Error(`Subcomando desconhecido: ${comando ?? '(nenhum)'}. Use ativar <issue> | desativar | status | renovar | registrar-pr <numero> | aprovar-sha <sha>`);
  }
}

function ehScriptPrincipal() {
  try {
    const normalizar = (c) => {
      const real = realpathSync(c);
      return process.platform === 'win32' ? real.toLowerCase() : real;
    };
    return normalizar(process.argv[1]) === normalizar(fileURLToPath(import.meta.url));
  } catch {
    return false;
  }
}

if (process.argv[1] && ehScriptPrincipal()) {
  try {
    const saida = executarCli(process.argv.slice(2));
    console.log(JSON.stringify(saida));
  } catch (e) {
    console.error(`ERRO ${e.message}`);
    process.exit(1);
  }
}
