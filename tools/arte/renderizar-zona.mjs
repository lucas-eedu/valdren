// Renderiza um .tmj do Valdren em PNG com o Edge headless (prévias de mapa em docs/arte/imagens).
// Uso: node tools/arte/renderizar-zona.mjs <tmj> <saida.png> [x0 y0 largura altura] [escala]
import { readFileSync, writeFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import path from "node:path";

const [, , tmjPath, outPng, ...rest] = process.argv;
const tmj = JSON.parse(readFileSync(tmjPath, "utf8"));
import { fileURLToPath } from "node:url";
const tmjDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", "data", "zones");
const [x0, y0, w, h] = rest.length >= 4 ? rest.slice(0, 4).map(Number) : [0, 0, tmj.width, tmj.height];
const scale = rest.length >= 5 ? Number(rest[4]) : 1;

const tilesets = tmj.tilesets.map((ts) => {
  const tsjPath = path.resolve(tmjDir, ts.source);
  const tsj = JSON.parse(readFileSync(tsjPath, "utf8"));
  const img = path.resolve(path.dirname(tsjPath), tsj.image).replace(/\\/g, "/");
  return { firstgid: ts.firstgid, columns: tsj.columns, tw: tsj.tilewidth, th: tsj.tileheight, img: "file:///" + img };
});

const layers = tmj.layers
  .filter((l) => l.type === "tilelayer" && l.name !== "colisao" && l.visible !== false)
  .map((l) => ({ name: l.name, data: l.data }));

const html = `<!doctype html><html><body style="margin:0;background:#000;overflow:hidden">
<canvas id="c" width="${w * 32 * scale}" height="${h * 32 * scale}"></canvas>
<script>
const TS=${JSON.stringify(tilesets)};const L=${JSON.stringify(layers)};
const W=${tmj.width},X0=${x0},Y0=${y0},WW=${w},HH=${h},S=${scale};
const c=document.getElementById('c').getContext('2d');c.imageSmoothingEnabled=false;c.scale(S,S);
let n=0;const imgs=TS.map(t=>{const i=new Image();i.onload=()=>{if(++n===TS.length)draw();};i.src=t.img;return i;});
function draw(){for(const l of L){for(let y=0;y<HH;y++)for(let x=0;x<WW;x++){
 let g=l.data[(Y0+y)*W+(X0+x)]>>>0;g&=0x1fffffff;if(!g)continue;
 let k=-1;for(let i=0;i<TS.length;i++)if(TS[i].firstgid<=g)k=i;if(k<0)continue;
 const t=TS[k],id=g-t.firstgid,sx=(id%t.columns)*32,sy=Math.floor(id/t.columns)*32;
 c.drawImage(imgs[k],sx,sy,32,32,x*32,y*32,32,32);}}document.title='pronto';}
</script></body></html>`;
const htmlPath = path.resolve(path.dirname(outPng), "render-tmp.html");
writeFileSync(htmlPath, html);
const edge = "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe";
execFileSync(edge, [
  "--headless", "--disable-gpu", "--allow-file-access-from-files", "--virtual-time-budget=8000",
  `--screenshot=${path.resolve(outPng)}`, `--window-size=${w * 32 * scale},${h * 32 * scale}`,
  "file:///" + htmlPath.replace(/\\/g, "/"),
], { stdio: "ignore" });
console.log("ok", outPng);
