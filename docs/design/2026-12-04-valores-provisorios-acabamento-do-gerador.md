# Valores provisórios do acabamento do gerador (#225)

Status: **proposta provisória, a revisar pelo Lucas.** Os valores foram escolhidos por delegação (o Lucas delegou as escolhas pequenas em 2026-12-03 e 2026-12-04) e ficam em `data/geracao/terreno.json`, na seção `acabamento`, marcada com `"provisorio": true`. Uma zona pode trocar o `acabamento` inteiro no próprio arquivo de `data/geracao/zonas/`.

Como funciona cada passada: `docs/tecnico/2026-12-03-gerador-de-zonas.md`, seção "Acabamento (#225)". Resultado nas zonas: `docs/arte/2026-12-04-padrao-da-vila-no-gerador.md`.

## Valores padrão

| Valor | Padrão | Motivo |
| --- | --- | --- |
| `blocosMaterial` | `terra`, `terra_escura`, `terra_vermelha`, `areia`, `cascalho_escuro`, `mata_escura` | A lista do comentário "Missão: decisão" e da passada de transição da Vila, mais a `mata_escura`, que o carimbo do santuário da Orla traz no `chao` e que ficava com borda reta contra a grama. |
| `pisosDuros` | espinha 3×3 `[[513, 514, 515], [545, 546, 547], [577, 578, 579]]`, lajota 4×3 `[[848..851], [880..883], [912..915]]` e deque 2×2 `[[657, 658], [658, 657]]` | Os mesmos tiles da Vila (`tools/arte/compor-vila-de-tharn.mjs`). Nenhum tem `colide` no `lpc-terreno.tsj`. |
| `detalhes.tiles` | `774` (peso 1), `694`, `695` e `697` (peso 2 cada) | A lista de pedrinhas e tufos da Vila. Os tufos pesam mais, como na Vila (3 dos 4 tiles). Nenhum tem `colide`. |
| `detalhes.densidade` | 0,07 | Um pouco abaixo dos 9 % da Vila, porque as zonas de caça já têm mais vegetação e o pedido foi "nada apertado demais". |
| `detalhes.densidadeBeira` | 0,12 | Perto dos 10 % de tufos junto da pedra na Vila, para marcar as beiras do caminho e dos pisos de material. |
| `detalhes.agrupamento` | 0,6 | Agrupa em tufos sem deixar áreas vazias demais. |
| `detalhes.escala` | 6 | Manchas de 5 a 8 tiles, o tamanho das moitas de grama. |
| `manchasFloridas.tentativas` | 120 (Granjas: 0) | A Vila tentou 260 num mapa com menos área livre; as zonas têm floresta na borda e já têm `grama_florida` nas `manchas`. Nas Granjas é 0, porque o chão é de terra queimada e o teste da zona proíbe grama florida. |
| `manchasFloridas` tamanho | 3 a 6 de largura, 3 a 5 de altura | O mesmo tamanho da Vila. |
| `bordaClareira.largura` | 2 | Um anel de árvores em volta das áreas abertas, sem fechar a passagem. |
| `bordaClareira.densidade` | 0,2 | Entre o campo (0,015 a 0,02) e a floresta (0,25 a 0,35). Nenhum teste de zona precisou de valor menor. |
| `composicao.objetos` | `tronco_cortado` (peso 1) | O único objeto do catálogo com licença conferida e recorte inteiro que cabe em "caixas, barris e lenha". Os `barris` saíram porque o recorte de 96×64 do catálogo cortava o barril da direita; o recorte foi corrigido para 64×64 em 2026-12-04 e eles podem voltar. |
| `composicao.porCarimbo` | 2 | Um canto com objetos de cada lado, sem cercar a construção. |
| `composicao.carimbos` | padrão vazio; Pastos: `moinho-abandonado`; Vau: `acampamento-brask`; Granjas: `granja-queimada` e `celeiro-queimado`; Guarnição: `torre-ruina`; Colinas, Orla e Pedreira: nenhum | Só construções. Ficam de fora o cemitério, as cercas, o espantalho, a ponte e o santuário, e a torre das Colinas, que fica no platô e tem pontos de missão em volta. |

Valores técnicos que não mudam o jogo: canais de ruído de `0xE00` a `0x1300`, sem repetir os canais que já existiam; anel da composição de 2 a 3 tiles; até 3 passadas para fechar faixas de 1 tile dentro dos carimbos.

## Escolhas por delegação

- **Sombras ficam fora desta issue.** Nem `lpc-terreno-blocos.json` nem `lpc-objetos.json` catalogam peças de sombra. Catalogar é trabalho de arte (`área:arte`), fora da esteira.
- **A composição usa só `tronco_cortado`.** `lenha`, `sacos` e as caixas estão com `licencaConferida: false` no catálogo e entram quando a licença for conferida. Os `barris` têm licença, mas o recorte de 96×64 do catálogo cortava o barril da direita. O recorte foi corrigido para 64×64 em 2026-12-04; devolvê-los à composição exige regerar as zonas e fica a revisar.
- **Material no `chao` dos carimbos.** Um piso de material que o carimbo traz no `chao` (a `mata_escura` do santuário da Orla) entra na transição como os do `chao_2`: com o `chao_2` vazio, vai para o `chao_2`, por cima da grama, com a peça do papel.
- **Tabuleiro da ponte conta como água.** Nos carimbos `sobreAgua`, o piso duro do tabuleiro conta como água no cálculo das bordas, porque a água continua por baixo da ponte. A faixa de 1 tile de água entre o tabuleiro e a grama ganha a borda do lado da grama.
- **As clareiras continuam sem árvore por dentro.** Elas protegem as áreas dos monstros; as árvores entram no anel em volta delas. Por isso, quando a construção fica dentro de uma clareira (como o moinho dos Pastos), o anel da composição cai na clareira e a construção pode ficar sem objetos em volta.
- **A margem reservada dos carimbos não vira piso.** A faixa de 1 tile entre o piso de um carimbo e uma mancha do gerador continua grama, com as duas bordas desenhadas. Só a grama que recorta por cima de um piso duro ou de uma faixa fina pode ocupar essa margem.
- **As prévias são da zona inteira, em escala 0,25** (768×768).
