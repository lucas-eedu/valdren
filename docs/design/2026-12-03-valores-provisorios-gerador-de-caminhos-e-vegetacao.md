# Valores provisórios do gerador de caminhos e vegetação (zonas v2, parte 2)

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores da issue #145 (gerador de zonas v2, parte 2: caminhos, pontes, vegetação, densidade mínima e carimbos). Nenhum é número de balanceamento nem texto de jogo: são parâmetros técnicos de geração, trocáveis só editando `data/geracao/terreno.json` (que tem `"provisorio": true`). A configuração de cada zona pode trocar `vegetacao` e `pontes` (por exemplo, as Granjas com `arvore_seca`, nas #146 a #151). O funcionamento está em `docs/tecnico/2026-12-03-gerador-de-zonas.md`; os valores da parte 1, em `docs/design/2026-12-03-valores-provisorios-gerador-de-terreno.md`.

## Valores

| Valor | Proposta | Campo em `terreno.json` | Motivo |
| --- | --- | --- | --- |
| Bloco dos caminhos | `terra` | `caminho.bloco` | O catálogo diz "caminhos, estradas e praça" para `terra` |
| Largura do caminho | 2 a 3 tiles, por ruído 1D com escala 12 | `caminho.larguraMin`, `caminho.larguraMax`, `caminho.escalaLargura` | Pedido da issue; 2 é o mínimo que o bloco desenha |
| Curvas | `pesoCurva` 4, ruído com escala 10 | `caminho.pesoCurva`, `caminho.escalaCurva` | Desvio visível sem zigue-zague |
| Custo por célula de água no traçado | 40 | `caminho.custoAgua` | Desvia da água e cruza onde ela é mais estreita |
| Faixa de floresta na borda | 6 tiles | `vegetacao.bordaFloresta` | "Florestas densas nas bordas" sem tomar a zona de 96×96 |
| Densidade na floresta | 0,35 das células candidatas | `vegetacao.densidadeFloresta` | Mata fechada, ainda com frestas (as bases ocupam 1 a 3 tiles) |
| Densidade no campo | 0,015 | `vegetacao.densidadeCampo` | "Árvores e arbustos soltos" |
| Objetos de floresta | `carvalho` (peso 2), `arvore_pequena` (peso 3) | `vegetacao.objetosFloresta` | Únicas árvores do catálogo alinhadas à grade e com licença conferida; o pinheiro tem o tronco fora da grade |
| Objetos de campo | `arvore_pequena` (3), `carvalho` (1), `arbusto_grande_2` (3), `tronco_cortado` (1) | `vegetacao.objetosCampo` | Conjunto dos Pastos do Moinho em `docs/arte/objetos-do-mundo.md`, só com os utilizáveis |
| Janela de densidade mínima | 20×20 | `densidade.janela` | Pedido da issue |
| Mancha de correção | 3×3 de `grama_florida` | `densidade.blocoCorrecao` (o tamanho 3×3 é regra fixa) | Último recurso quando nenhum objeto cabe na janela |
| Pontes | lista vazia (só os testes usam carimbos de ponte) | `pontes` | Não há arte de ponte alinhada à grade; os carimbos reais são do dono |
| Célula da base de um objeto | interseção de pelo menos metade da célula com `base` | (regra fixa) | Regra simples para objetos cuja base não cai na grade (por exemplo, `arvore_pequena`) |
| Pasta padrão dos carimbos | `tools/carimbos/` | (opção `--carimbos`) | Pedido da issue |

## Pendências de arte (fora da esteira)

- Montar no Tiled os carimbos reais em `tools/carimbos/` (casa, praça da vila, acampamento, santuário) e os carimbos de ponte (horizontal e vertical, nos vãos de riacho e de rio).
- Recortar ou recatalogar na grade de 32 px os objetos `pinheiro_tronco`, `arbusto_grande`, `pedra_grande`, `porta_madeira`, `ponte_madeira` e `parede_tijolo`, para o gerador poder usá-los.
