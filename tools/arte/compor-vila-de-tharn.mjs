// Monta a Vila de Tharn feita à mão (#224) sobre a base do gerador v2.
// Uso: node tools/arte/compor-vila-de-tharn.mjs <base.tmj> <saida.tmj>
// A base é a Vila gerada pelo gerador v2 (data/geracao/zonas/vila-de-tharn.json, sem a marca ajustada_a_mao).
// Referência para a #225: tiles e regras de piso, transição, árvores e água usados na cena feita à mão.
import { readFileSync, writeFileSync } from "node:fs";
import path from "node:path";

const [, , inPath, outPath] = process.argv;
import { fileURLToPath } from "node:url";
const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..");
const z = JSON.parse(readFileSync(inPath, "utf8"));
const W = z.width, H = z.height;
const L = Object.fromEntries(z.layers.filter((l) => l.type === "tilelayer").map((l) => [l.name, l.data]));
const FG = Object.fromEntries(z.tilesets.map((t) => [path.basename(t.source, ".tsj"), t.firstgid]));
const COL = 121; // tile de colisão (terreno.json)

// gid de um tile local de um tileset
const T = (ts, id) => FG[ts] + id;
const ter = (id) => T("lpc-terreno", id);
const dec = (id) => T("lpc-vila-decoracoes", id);
const cer = (id) => T("lpc-vila-cercas", id);

let seed = 224;
const rnd = () => ((seed = (seed * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff);
const pick = (a) => a[Math.floor(rnd() * a.length)];

const set = (layer, x, y, g) => { if (x >= 0 && y >= 0 && x < W && y < H) L[layer][y * W + x] = g; };
const get = (layer, x, y) => L[layer][y * W + x];
const rect = (x0, y0, w, h, f) => { for (let y = y0; y < y0 + h; y++) for (let x = x0; x < x0 + w; x++) f(x, y); };

// ---------- 1. limpa o miolo da paliçada ----------
const IN = { x: 22, y: 14, w: 52, h: 48 };
rect(IN.x, IN.y, IN.w, IN.h, (x, y) => {
  for (const n of ["chao_2", "decoracao", "objetos", "acima", "colisao"]) set(n, x, y, 0);
  set("chao", x, y, ter(pick([181, 182, 183, 118, 118, 118])));
});

rect(40, 0, 15, 12, (x, y) => {
  for (const n of ["chao_2", "decoracao", "objetos", "acima", "colisao"]) set(n, x, y, 0);
  set("chao", x, y, ter(pick([181, 182, 183, 118, 118, 118])));
});

rect(36, 64, 15, 8, (x, y) => {
  for (const n of ["chao_2", "decoracao", "objetos", "acima", "colisao"]) set(n, x, y, 0);
  set("chao", x, y, ter(pick([181, 182, 183, 118, 118, 118])));
});
rect(42, 62, 4, 2, (x, y) => { set("chao_2", x, y, 0); set("decoracao", x, y, 0); });

// ---------- 2. pisos ----------
// pedra desenhada em espinha: miolo 3x3
const ESPINHA = [[513, 514, 515], [545, 546, 547], [577, 578, 579]];
// lajota cinza (ruas): bloco 4x3 que se repete
const LAJE = [[848, 849, 850, 851], [880, 881, 882, 883], [912, 913, 914, 915]];
// máscara de piso de pedra: as ruas e a praça só marcam; aplicarPedra() desenha com as bordas de grama
const PEDRA = new Uint8Array(W * H);
const RP = { x: IN.x, y: 0, w: IN.w, h: 72 };
const pedra = (x, y) => x >= 0 && y >= 0 && x < W && y < H && PEDRA[y * W + x] === 1;
const rua = (x0, y0, w, h) => rect(x0, y0, w, h, (x, y) => { PEDRA[y * W + x] = 1; });
const praca = rua;
const moldura = (x0, y0, w, h) => rect(x0, y0, w, h, (x, y) => { if (x === x0 || y === y0 || x === x0 + w - 1 || y === y0 + h - 1) set("chao_2", x, y, ter(LAJE[y % 3][x % 4])); });
// bordas de grama (bloco "grama" do gerador): a grama de borda fica por cima da pedra, recortada
const BLOCOS = JSON.parse(readFileSync(`${REPO}/data/tilesets/lpc-terreno-blocos.json`, "utf8")).blocos;
const G = BLOCOS.find((b) => b.nome === "grama").tiles;
function aplicarPedra() {
  // contorno orgânico: a pedra avança 1 tile aqui e ali, e some em alguns cantos
  const base = PEDRA.slice();
  rect(IN.x + 1, IN.y + 1, IN.w - 2, IN.h - 2, (x, y) => {
    const i = y * W + x;
    const vizinhosPedra = [[1, 0], [-1, 0], [0, 1], [0, -1]].filter(([dx, dy]) => base[(y + dy) * W + x + dx]).length;
    if (!base[i] && vizinhosPedra === 1 && rnd() < 0.28) PEDRA[i] = 1;
  });
  // sem faixas de grama de 1 tile entre pedras (não há peça para isso): vira pedra
  for (let passo = 0; passo < 4; passo++) rect(RP.x, RP.y, RP.w, RP.h, (x, y) => {
    if (pedra(x, y)) return;
    if ((pedra(x - 1, y) && pedra(x + 1, y)) || (pedra(x, y - 1) && pedra(x, y + 1))) PEDRA[y * W + x] = 1;
  });
  rect(RP.x, RP.y, RP.w, RP.h, (x, y) => {
    const piso = ter(ESPINHA[y % 3][x % 3]);
    if (pedra(x, y)) { set("chao", x, y, piso); set("chao_2", x, y, 0); return; }
    const n = pedra(x, y - 1), s = pedra(x, y + 1), o = pedra(x - 1, y), l = pedra(x + 1, y);
    let t = null;
    if (n && o) t = G.canto_sup_esq; else if (n && l) t = G.canto_sup_dir;
    else if (s && o) t = G.canto_inf_esq; else if (s && l) t = G.canto_inf_dir;
    else if (n) t = G.borda_sup; else if (s) t = G.borda_inf; else if (o) t = G.borda_esq; else if (l) t = G.borda_dir;
    else if (pedra(x - 1, y - 1)) t = G.interno_falta_sup_esq; else if (pedra(x + 1, y - 1)) t = G.interno_falta_sup_dir;
    else if (pedra(x - 1, y + 1)) t = G.interno_falta_inf_esq; else if (pedra(x + 1, y + 1)) t = G.interno_falta_inf_dir;
    if (t != null) { set("chao", x, y, piso); set("chao_2", x, y, ter(t)); }
  });
  // tufos de grama nascendo entre as pedras perto das bordas
  rect(IN.x, IN.y, IN.w, IN.h, (x, y) => {
    if (!pedra(x, y)) return;
    const perto = !pedra(x - 1, y) || !pedra(x + 1, y) || !pedra(x, y - 1) || !pedra(x, y + 1);
    if (perto && rnd() < 0.10) set("decoracao", x, y, ter(pick([694, 695, 697])));
  });
}
// deque de madeira (mercado e cais)
const DEQUE = [[657, 658], [658, 657]];
const deque = (x0, y0, w, h) => rect(x0, y0, w, h, (x, y) => set("chao_2", x, y, ter(DEQUE[y % 2][x % 2])));
// canteiro de terra arada com borda de grama (horta)
const horta = (x0, y0, w, h) => rect(x0, y0, w, h, (x, y) => {
  const t = y === y0 ? 0 : y === y0 + h - 1 ? 2 : 1, s = x === x0 ? 0 : x === x0 + w - 1 ? 2 : 1;
  set("chao_2", x, y, ter([[549, 550, 551], [581, 582, 583], [613, 614, 615]][t][s]));
});

// ---------- 3. carimbos ----------
const stampCache = {};
function carimbo(nome, x0, y0, { semChao = true } = {}) {
  const s = stampCache[nome] ??= JSON.parse(readFileSync(`${REPO}/tools/carimbos/${nome}.tmj`, "utf8"));
  const remap = (g) => {
    if (!g) return 0;
    let best = null;
    for (const t of s.tilesets) if (t.firstgid <= g && (!best || t.firstgid > best.firstgid)) best = t;
    return FG[path.basename(best.source, ".tsj")] + (g - best.firstgid);
  };
  for (const l of s.layers) {
    if (l.type !== "tilelayer" || !L[l.name]) continue;
    if (semChao && l.name === "chao") continue;
    for (let y = 0; y < s.height; y++) for (let x = 0; x < s.width; x++) {
      const g = l.data[y * s.width + x];
      if (g) set(l.name, x0 + x, y0 + y, l.name === "colisao" ? COL : remap(g));
    }
  }
}
// objeto de vários tiles a partir de um tileset (linhas de ids locais); colide nas linhas indicadas
function objeto(fn, rows, x0, y0, { layer = "objetos", acima = 0, colide = [] } = {}) {
  rows.forEach((row, dy) => row.forEach((id, dx) => {
    if (id == null) return;
    set(dy < acima ? "acima" : layer, x0 + dx, y0 + dy, fn(id));
    if (colide.includes(dy)) set("colisao", x0 + dx, y0 + dy, COL);
  }));
}

// ======== PLANTA (rodada 3) ========
// ruas de lajota
rua(45, 0, 4, 24);   // rua norte (portão norte → praça)
rua(22, 21, 52, 3);   // rua dos templos (Doran ↔ Mareth)
rua(45, 37, 4, 16);   // praça → rua dos mestres
rua(22, 53, 42, 3);   // rua dos mestres
rua(42, 56, 4, 15);    // rua sul → portão sul
// praça de pedra desenhada
praca(37, 24, 20, 13);
// abre a moldura onde as ruas entram na praça
praca(45, 24, 4, 1); praca(45, 36, 4, 1);
// moldura interna de lajota em volta do poço
aplicarPedra();
moldura(44, 26, 6, 6);
// mercado em deque
deque(57, 33, 8, 8);
// hortas
horta(23, 35, 11, 6);
horta(51, 57, 10, 4);
horta(23, 57, 11, 4);
// grama recortando por cima do deque (regra de transição)
{
  const DQ = new Set(DEQUE.flat().map((i) => ter(i)));
  const dq = (x, y) => x >= 0 && y >= 0 && x < W && y < H && DQ.has(get("chao_2", x, y));
  const alvo = [];
  rect(IN.x, IN.y, IN.w, IN.h, (x, y) => {
    if (dq(x, y) || pedra(x, y) || get("chao_2", x, y)) return;
    const n = dq(x, y - 1), s = dq(x, y + 1), o = dq(x - 1, y), l = dq(x + 1, y);
    let t = null;
    if (n && o) t = G.canto_sup_esq; else if (n && l) t = G.canto_sup_dir;
    else if (s && o) t = G.canto_inf_esq; else if (s && l) t = G.canto_inf_dir;
    else if (n) t = G.borda_sup; else if (s) t = G.borda_inf; else if (o) t = G.borda_esq; else if (l) t = G.borda_dir;
    else if (dq(x - 1, y - 1)) t = G.interno_falta_sup_esq; else if (dq(x + 1, y - 1)) t = G.interno_falta_sup_dir;
    else if (dq(x - 1, y + 1)) t = G.interno_falta_inf_esq; else if (dq(x + 1, y + 1)) t = G.interno_falta_inf_dir;
    if (t != null) alvo.push([x, y, t]);
  });
  for (const [x, y, t] of alvo) { set("chao", x, y, ter(DEQUE[y % 2][x % 2])); set("chao_2", x, y, ter(t)); }
}

// construções
carimbo("templo-doran", 26, 11);
carimbo("posto-capita", 52, 12);
carimbo("forja-olna", 63, 25);
carimbo("casa-madeira-1", 22, 25);
carimbo("casa-madeira-2", 26, 25);
carimbo("casa-madeira-1", 30, 25);
carimbo("casa-madeira-2", 66, 33);
carimbo("mestre-dk", 25, 46);
carimbo("mestre-arqueiro", 34, 46);
carimbo("mestre-mago", 51, 46);
carimbo("mestre-healer", 59, 46);
carimbo("casa-tobias", 65, 52);

// poço com telhado no meio da praça (2x3: 222 223 / 238 239 / 254 255)
objeto(dec, [[222, 223], [238, 239], [254, 255]], 46, 27, { acima: 1, colide: [2] });

// barracas do mercado: toldos listrados sobre balcões
const BARRACA = [[421, 422, 423], [437, 438, 439], [453, 454, 455], [469, 470, 471]];
objeto(dec, BARRACA, 58, 33, { acima: 2, colide: [3] });
objeto(dec, BARRACA, 61, 33, { acima: 2, colide: [3] });

// ---------- transição de terreno (regra: toda troca de terreno tem borda recortada) ----------
// Cada mancha de terra, terra escura, terra vermelha, areia ou cascalho do mapa inteiro (carimbos e
// gerador) vira miolo do seu bloco e ganha as bordas do próprio bloco por cima do vizinho (grama ou pedra).
{
  const MAT = ["terra", "terra_escura", "terra_vermelha", "areia", "cascalho_escuro"].map((n) => BLOCOS.find((b) => b.nome === n));
  const donoDe = new Map();
  for (const b of MAT) for (const [k, v] of Object.entries(b.tiles)) for (const id of [].concat(v)) donoDe.set(ter(id), b);
  const M = new Array(W * H).fill(null);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const b = donoDe.get(get("chao_2", x, y)); if (b) M[y * W + x] = b; }
  const mat = (x, y, b) => x >= 0 && y >= 0 && x < W && y < H && M[y * W + x] === b;
  // sem faixa de 1 tile entre manchas do mesmo bloco (não há peça): completa com o bloco
  for (let passo = 0; passo < 3; passo++) for (let y = 1; y < H - 1; y++) for (let x = 1; x < W - 1; x++) {
    if (M[y * W + x] || pedra(x, y) || get("objetos", x, y) || get("colisao", x, y)) continue;
    const b = (M[y * W + x - 1] && M[y * W + x - 1] === M[y * W + x + 1]) ? M[y * W + x - 1]
      : (M[(y - 1) * W + x] && M[(y - 1) * W + x] === M[(y + 1) * W + x]) ? M[(y - 1) * W + x] : null;
    if (b) M[y * W + x] = b;
  }
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const b = M[y * W + x]; if (!b) continue;
    const t = b.tiles;
    const n = !mat(x, y - 1, b) && y > 0, s = !mat(x, y + 1, b) && y < H - 1, o = !mat(x - 1, y, b) && x > 0, l = !mat(x + 1, y, b) && x < W - 1;
    let id;
    if ((n && s) || (o && l)) id = pick([t.miolo, ...t.variacoes]); // faixa estreita: fica cheia
    else if (n && o) id = t.canto_sup_esq; else if (n && l) id = t.canto_sup_dir;
    else if (s && o) id = t.canto_inf_esq; else if (s && l) id = t.canto_inf_dir;
    else if (n) id = t.borda_sup; else if (s) id = t.borda_inf; else if (o) id = t.borda_esq; else if (l) id = t.borda_dir;
    else if (!mat(x - 1, y - 1, b) && x > 0 && y > 0) id = t.interno_falta_sup_esq;
    else if (!mat(x + 1, y - 1, b) && x < W - 1 && y > 0) id = t.interno_falta_sup_dir;
    else if (!mat(x - 1, y + 1, b) && x > 0 && y < H - 1) id = t.interno_falta_inf_esq;
    else if (!mat(x + 1, y + 1, b) && x < W - 1 && y < H - 1) id = t.interno_falta_inf_dir;
    else id = pick([t.miolo, t.miolo, ...t.variacoes]);
    set("chao_2", x, y, ter(id));
    // por baixo da borda: pedra se a borda encosta numa rua, senão grama
    const vizPedra = [[0, -1], [0, 1], [-1, 0], [1, 0]].find(([a, c]) => pedra(x + a, y + c));
    set("chao", x, y, vizPedra ? ter(ESPINHA[y % 3][x % 3]) : ter(pick([181, 182, 183, 118, 118])));
  }
  // faixas finas (1 tile) não têm borda própria nos dois lados: a grama vizinha recorta por cima delas
  const fino = (x, y) => {
    if (x < 1 || y < 1 || x >= W - 1 || y >= H - 1) return null;
    const b = M[y * W + x]; if (!b) return null;
    const ns = !mat(x, y - 1, b) && !mat(x, y + 1, b), ol = !mat(x - 1, y, b) && !mat(x + 1, y, b);
    return ns || ol ? b : null;
  };
  for (let y = 1; y < H - 1; y++) for (let x = 1; x < W - 1; x++) {
    if (M[y * W + x] || pedra(x, y) || get("chao_2", x, y)) continue;
    const viz = (a, c) => fino(x + a, y + c);
    const n = viz(0, -1), s = viz(0, 1), o = viz(-1, 0), l = viz(1, 0);
    let t = null;
    if (n && o) t = G.canto_sup_esq; else if (n && l) t = G.canto_sup_dir;
    else if (s && o) t = G.canto_inf_esq; else if (s && l) t = G.canto_inf_dir;
    else if (n) t = G.borda_sup; else if (s) t = G.borda_inf; else if (o) t = G.borda_esq; else if (l) t = G.borda_dir;
    else if (viz(-1, -1)) t = G.interno_falta_sup_esq; else if (viz(1, -1)) t = G.interno_falta_sup_dir;
    else if (viz(-1, 1)) t = G.interno_falta_inf_esq; else if (viz(1, 1)) t = G.interno_falta_inf_dir;
    if (t == null) continue;
    const b = n || s || o || l || viz(-1, -1) || viz(1, -1) || viz(-1, 1) || viz(1, 1);
    set("chao", x, y, ter(b.tiles.miolo));
    set("chao_2", x, y, ter(t));
  }
}

// ---------- água: árvores nunca em água; poça do cais com borda do bloco de água ----------
const AG = BLOCOS.filter((b) => b.nome.startsWith("agua"));
const AGUA = new Set(AG.flatMap((b) => Object.values(b.tiles).flat().map((i) => ter(i))));
const agua = (x, y) => x >= 0 && y >= 0 && x < W && y < H && AGUA.has(get("chao", x, y));
{
  const A = AG.find((b) => b.nome === "agua_na_grama").tiles;
  const q = { x: 0, y: 66, w: 12, h: 12 };
  const mask = new Uint8Array(W * H);
  rect(q.x, q.y, q.w, q.h, (x, y) => { if (agua(x, y)) mask[y * W + x] = 1; });
  const m = (x, y) => x >= 0 && y >= 0 && x < W && y < H && (mask[y * W + x] === 1 || (!(x >= q.x && x < q.x + q.w && y >= q.y && y < q.y + q.h) && agua(x, y)));
  rect(q.x, q.y, q.w, q.h, (x, y) => {
    if (!mask[y * W + x]) return;
    const n = !m(x, y - 1), s = !m(x, y + 1), o = !m(x - 1, y) && x > 0, l = !m(x + 1, y);
    let id;
    if ((n && s) || (o && l)) id = A.miolo;
    else if (n && o) id = A.canto_sup_esq; else if (n && l) id = A.canto_sup_dir;
    else if (s && o) id = A.canto_inf_esq; else if (s && l) id = A.canto_inf_dir;
    else if (n) id = A.borda_sup; else if (s) id = A.borda_inf; else if (o) id = A.borda_esq; else if (l) id = A.borda_dir;
    else if (!m(x - 1, y - 1)) id = A.interno_falta_sup_esq; else if (!m(x + 1, y - 1)) id = A.interno_falta_sup_dir;
    else if (!m(x - 1, y + 1)) id = A.interno_falta_inf_esq; else if (!m(x + 1, y + 1)) id = A.interno_falta_inf_dir;
    else id = A.miolo;
    set("chao", x, y, ter(id));
  });
}

// ---------- árvores e moitas (objetos do catálogo do gerador) ----------
const OBJS = JSON.parse(readFileSync(`${REPO}/data/tilesets/lpc-objetos.json`, "utf8")).objetos;
const TSN = { terreno: "lpc-terreno", construcoes: "lpc-construcoes", diversos: "lpc-objetos-diversos" };
const PONTOS = z.layers.find((l) => l.name === "pontos").objects.map((o) => [Math.floor(o.x / 32), Math.floor(o.y / 32)]);
const DENTRO = { x: IN.x, y: IN.y, w: IN.w, h: IN.h, fora: false, ok: (x, y) => x >= IN.x && x < IN.x + IN.w && y >= IN.y && y < IN.y + IN.h };
const corredor = (x, y) => (x >= 40 && x <= 53 && y <= 13) || (x >= 37 && x <= 50 && y >= 60 && y <= 75);
const FORA = { x: 0, y: 0, w: W, h: H, fora: true, ok: (x, y) => x >= 0 && y >= 0 && x < W && y < H && !(x >= 19 && x <= 76 && y >= 11 && y <= 64) && !corredor(x, y) };
let REGIAO = DENTRO;
function objLpc(nome, x0, y0, testar = false) {
  const o = OBJS.find((v) => v.nome === nome);
  const w = o.w / 32 | 0, h = o.h / 32 | 0;
  const dentro = (r, px, py) => r && px >= r.x && px < r.x + r.w && py >= r.y && py < r.y + r.h;
  if (testar) {
    for (let dy = 0; dy < Math.ceil(o.h / 32); dy++) for (let dx = 0; dx < Math.ceil(o.w / 32); dx++) {
      const x = x0 + dx, y = y0 + dy;
      if (!REGIAO.ok(x, y)) return false;
      if (REGIAO.fora && get("chao_2", x, y)) return false;
      if (agua(x, y) || agua(x + 1, y) || agua(x - 1, y) || agua(x, y + 1)) return false;
      if (pedra(x, y) || get("objetos", x, y) || get("acima", x, y) || get("colisao", x, y)) return false;
      if (dentro(o.base, dx * 32, dy * 32) && (get("chao_2", x, y) || [[1, 0], [-1, 0], [0, 1], [0, -1]].some(([a, b]) => pedra(x + a, y + b)))) return false;
      if (PONTOS.some(([px, py]) => Math.abs(px - x) < 3 && Math.abs(py - y) < 3)) return false;
    }
    return true;
  }
  const cols = 32;
  for (let dy = 0; dy < Math.ceil(o.h / 32); dy++) for (let dx = 0; dx < Math.ceil(o.w / 32); dx++) {
    const px = o.x + dx * 32, py = o.y + dy * 32, id = (py / 32) * cols + px / 32;
    const g = T(TSN[o.tileset], id), x = x0 + dx, y = y0 + dy;
    if (dentro(o.acima, dx * 32, dy * 32)) set("acima", x, y, g); else set("objetos", x, y, g);
    if (dentro(o.base, dx * 32, dy * 32)) set("colisao", x, y, COL);
  }
  return true;
}
function arborizar(qtd, tipos) {
  let feitas = 0;
  for (let t = 0; t < qtd * 400 && feitas < qtd; t++) {
    const nome = pick(tipos);
    const x = REGIAO.x + Math.floor(rnd() * REGIAO.w), y = REGIAO.y + Math.floor(rnd() * REGIAO.h);
    if (objLpc(nome, x, y, true)) { objLpc(nome, x, y); feitas++; }
  }
  return feitas;
}

// ---------- acabamento ----------
// postes de lanterna (2 tiles: cúpula acesa 45 em cima, poste 61 embaixo) nos cantos da praça e nas ruas
const con = (id) => T("lpc-construcoes", id);
const lanterna = (x, y) => objeto(con, [[733], [765]], x, y - 1, { acima: 1, colide: [1] });
[[38, 25], [55, 25], [38, 34], [55, 34], [44, 19], [49, 19], [44, 52], [49, 52]].forEach(([x, y]) => lanterna(x, y));
// bancos (2 tiles) virados para o poço
const banco = (x, y) => objeto(dec, [[550, 551]], x, y, { colide: [0] });
[[41, 28], [41, 31], [51, 28], [51, 31]].forEach(([x, y]) => banco(x, y));
// placas penduradas de loja na frente do mercado e da forja
objeto(dec, [[8]], 57, 32, { layer: "objetos" });
objeto(dec, [[26]], 66, 31, { layer: "objetos" });
// barris, caixas e sacos em volta do mercado
// horta com plantação: brotos e pés de tomate/milho em fileiras
const PLANTAS = [777, 778, 779, 809, 810, 811, 873, 874, 905, 906];
for (const [x0, y0, w, h] of [[23, 35, 11, 6], [51, 57, 10, 4], [23, 57, 11, 4]]) {
  for (let y = y0 + 1; y < y0 + h - 1; y++) for (let x = x0 + 1; x < x0 + w - 1; x += 1) {
    if ((y - y0) % 2 === 1) set("decoracao", x, y, ter(pick(PLANTAS)));
  }
}
// cerca em volta da horta grande (cercas: trecho horizontal 0..3 da linha 0)
const cercaH = (x0, y, w) => { for (let x = x0; x < x0 + w; x++) { set("objetos", x, y, cer(x === x0 ? 0 : x === x0 + w - 1 ? 2 : 1)); set("colisao", x, y, COL); } };
cercaH(22, 34, 13); cercaH(22, 41, 13);
// árvores e moitas nos gramados
console.log("arvores", arborizar(45, ["carvalho", "arvore_pequena", "arvore_pequena"]));
arborizar(8, ["arbusto_grande", "arbusto_grande_2"]);
// barris no mercado (sobre o deque)
objLpc("barris", 61, 38);
objLpc("barris", 57, 38);
// bosque fora da paliçada
REGIAO = FORA;
console.log("bosque", arborizar(160, ["carvalho", "arvore_pequena", "arvore_pequena", "arvore_pequena"]));
console.log("moitas fora", arborizar(25, ["arbusto_grande", "arbusto_grande_2"]));
REGIAO = DENTRO;
// manchas de grama florida (autotile do bloco grama_florida) dentro e fora
const GF = BLOCOS.find((b) => b.nome === "grama_florida").tiles;
function mancha(x0, y0, w, h) {
  for (let y = y0; y < y0 + h; y++) for (let x = x0; x < x0 + w; x++) {
    if (x < 0 || y < 0 || x >= W || y >= H) return;
    if (pedra(x, y) || agua(x, y) || agua(x - 1, y) || agua(x + 1, y) || agua(x, y - 1) || agua(x, y + 1) || get("chao_2", x, y) || get("objetos", x, y) || get("colisao", x, y)) return;
  }
  for (let y = y0; y < y0 + h; y++) for (let x = x0; x < x0 + w; x++) {
    const t = y === y0 ? 0 : y === y0 + h - 1 ? 2 : 1, c = x === x0 ? 0 : x === x0 + w - 1 ? 2 : 1;
    const k = [["canto_sup_esq", "borda_sup", "canto_sup_dir"], ["borda_esq", "miolo", "borda_dir"], ["canto_inf_esq", "borda_inf", "canto_inf_dir"]][t][c];
    set("chao_2", x, y, ter(k === "miolo" ? pick([GF.miolo, ...GF.variacoes]) : GF[k]));
  }
}
for (let i = 0; i < 260; i++) mancha(Math.floor(rnd() * W), Math.floor(rnd() * H), 3 + Math.floor(rnd() * 4), 3 + Math.floor(rnd() * 3));
// flores e tufos espalhados na grama, no mapa inteiro (decoracao, sem colisão)
const DETALHES = [774, 694, 695, 697];
rect(0, 0, W, H, (x, y) => {
  if (pedra(x, y) || agua(x, y) || get("chao_2", x, y) || get("objetos", x, y) || get("colisao", x, y) || get("decoracao", x, y)) return;
  if (rnd() < 0.09) set("decoracao", x, y, ter(pick(DETALHES)));
});

// ---------- grava ----------
const props = z.properties.filter((p) => !["ajustada_a_mao"].includes(p.name));
props.push({ name: "ajustada_a_mao", type: "bool", value: true });
z.properties = props;
const dados = [];
for (const l of z.layers) if (l.type === "tilelayer") { dados.push(l.data); l.data = "@@DADOS" + (dados.length - 1) + "@@"; }
let txt = JSON.stringify(z, null, 2);
txt = txt.replace(/"@@DADOS(\d+)@@"/g, (_, i) => {
  const d = dados[+i];
  const linhas = [];
  for (let r = 0; r < H; r++) linhas.push("        " + d.slice(r * W, (r + 1) * W).join(", "));
  return "[\n" + linhas.join(",\n") + "\n      ]";
});
writeFileSync(outPath, txt + "\n");
console.log("ok", outPath);
