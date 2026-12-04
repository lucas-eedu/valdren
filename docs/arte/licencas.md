# Licenças de arte e áudio de terceiros

Registro obrigatório pelo `AGENTS.md`: todo ativo de terceiros entra só com licença que permita uso comercial, com origem e licença anotadas aqui. Ativo sem registro aqui não entra no repositório.

## Regra de licença (decidida em 2026-12-01)

- **Aceitas:** CC0, OGA-BY 3.0 ou 4.0, CC-BY 4.0, e licenças próprias do autor que permitam uso comercial em jogo.
- **Evitadas:** CC-BY-SA e GPL (obrigações de compartilhamento num jogo comercial fechado) e CC-BY 3.0 sozinha (cláusula contra DRM, que pode complicar a Steam).
- Quando uma peça tem várias licenças alternativas, o Valdren usa a mais permissiva da lista acima.
- **Crédito:** OGA-BY e CC-BY exigem atribuição. Antes do primeiro teste com os amigos, o jogo precisa de uma tela de créditos que liste os autores dos arquivos `CREDITS.csv` desta pasta.
- **Exceção para a arte do mundo (decidida em 2026-12-02, #134):** tiles, objetos e construções do LPC podem entrar em **CC-BY-SA 3.0**, porque quase todo o terreno LPC só existe nessa licença e o dono aprovou a amostra sabendo da obrigação de compartilhamento. O que a gente modificar dessas peças também fica em CC-BY-SA, mas o código do jogo não é afetado. Peças **só em GPL ou LGPL** continuam evitadas. Bonecos e interface seguem a regra acima. Ver `docs/design/2026-12-02-direcao-de-arte.md`.

## Ativos

### LPC — bonecos com equipamento em camadas (provisório)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/provisorio/lpc/` |
| Origem | [Universal LPC Spritesheet Character Generator](https://github.com/LiberatedPixelCup/Universal-LPC-Spritesheet-Character-Generator), commit `86a3719ee4a7e2e9fb27c7c152e29a741d3e930a` (2026-11-20) |
| Baixado em | 2026-12-01 |
| Licença usada | OGA-BY 3.0 na maior parte; CC0 e CC-BY 4.0 em algumas peças. Licença, autores e link de cada arquivo em `client/assets/provisorio/lpc/CREDITS.csv` (linhas copiadas do `CREDITS.csv` do projeto original) |
| Uso | Arte provisória dos bonecos até a arte final (questão 5 de `docs/proximos-passos.md`) |
| Formato | Quadros de 64×64 px, 4 direções (cima, esquerda, baixo, direita), uma imagem por animação. Feito para mapas de tiles de 32×32 |

O que foi trazido, filtrado por licença:

- **Corpos:** masculino e feminino; cabeça humana; três cabelos (`plain`, `long_straight`, `buzzcut`).
- **Equipamento:** armadura de placas (torso, braços, pernas, pés), armadura de couro, cota de malha, calças, botas, luvas, elmos `greathelm` e `kettle`, capa.
- **Armas e escudo:** espada `arming`, espada longa, maça, cajados `simple` e `gnarled`, arco (só as peças com licença aceita) e escudo `crusader`.
- **Animações:** caminhar, parado, parado em combate, golpe, estocada, tiro, magia e dano. Armas e escudos vêm com todas as animações próprias deles.
- **Fora, por licença:** o chapéu de mago `celestial` (só CC-BY 3.0) e as partes do arco em CC-BY-SA ou GPL.

O movimento é em 8 direções (plano técnico, item 1) e o LPC tem 4. Na diagonal, o boneco usa a direção horizontal mais próxima, como é comum em jogos com sprites de 4 direções: com deslocamento `dx`, `dy`, `|dx| >= |dy|` vai para esquerda ou direita (`SpriteFacingRules` em `src/Valdren.Shared/Appearance/`; ver `docs/tecnico/boneco-em-camadas.md`).

#### Peças usadas pelo boneco (tarefa 5.3)

Das peças trazidas, o boneco usa hoje só estas (pasta relativa a `client/assets/provisorio/lpc/`, a mesma do catálogo `LpcPieces`). A licença escolhida é a primeira aceita na ordem da regra acima (CC0, depois OGA-BY, depois CC-BY 4.0), tirada das linhas da peça em `CREDITS.csv`; o teste `LpcPiecesTests` confere que toda folha usada tem linha em `CREDITS.csv` com licença aceita.

| Peça (pasta) | Uso | Licenças no `CREDITS.csv` | Licença escolhida |
| --- | --- | --- | --- |
| `aparencia/corpo/*`, `aparencia/cabeca/*`, `aparencia/cabelo/*` | corpo, cabeça e cabelo da aparência escolhida (#158) | ver a seção "LPC — camadas de aparência" abaixo | ver a seção abaixo |
| `torso/armour/leather/male` | Gibão de Tharn | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `legs/pantaloons/male` | Calças de Lavrador | OGA-BY 3.0, GPL 2.0, GPL 3.0, CC-BY-SA 3.0 | OGA-BY 3.0 |
| `feet/boots/basic/male` | Botas de Couro Cru | OGA-BY 3.0, CC-BY-SA 3.0, GPL 2.0, GPL 3.0 | OGA-BY 3.0 |
| `cape/solid` (`bg` e `fg`) | Capa de Viagem | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `shield/crusader` (`bg` e `fg/male`) | Escudo de Tábuas | OGA-BY 3.0 | OGA-BY 3.0 |
| `weapon/sword/arming` | Espada de Desbravador | OGA-BY 3.0 | OGA-BY 3.0 |
| `weapon/magic/simple` | Cajado de Aprendiz e Cetro do Templo | CC0 | CC0 |
| `weapon/ranged/bow/normal` | Arco de Freixo | OGA-BY 3.0+, GPL 3.0, CC-BY 4.0 | OGA-BY 3.0+ |
| `weapon/ranged/bow/arrow` | flecha do Arco de Freixo, no tiro | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `hat/helmet/kettle/adult` | elmos e capuzes dos sets (tarefa 8.6), menos o do DK no nível 10 | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `arms/hands/gloves/male` | luvas dos sets (tarefa 8.6), menos as Manoplas da Vigília | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `torso/chainmail/male` | Cota da Paliçada, Cota da Orla e Cota do Relicário (tarefa 8.6) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `torso/armour/plate/male` | Couraça da Vigília (tarefa 8.6) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `legs/armour/plate/male` | Grevas da Vigília (tarefa 8.6) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `feet/armour/plate/male` | Botas da Vigília (tarefa 8.6) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `arms/armour/plate/male` | Manoplas da Vigília (tarefa 8.6) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `hat/helmet/greathelm/male` | Elmo da Vigília (tarefa 8.6) | OGA-BY 3.0, CC-BY 3.0, CC-BY 4.0, GPL 2.0, GPL 3.0 | OGA-BY 3.0 |
| `torso/armour/leather/female` | variante feminina de `torso/armour/leather/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `torso/chainmail/female` | variante feminina de `torso/chainmail/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `torso/armour/plate/female` | variante feminina de `torso/armour/plate/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `legs/pantaloons/thin` | variante feminina de `legs/pantaloons/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 2.0, GPL 3.0 | OGA-BY 3.0 |
| `legs/armour/plate/thin` | variante feminina de `legs/armour/plate/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `feet/boots/basic/thin` | variante feminina de `feet/boots/basic/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 2.0, GPL 3.0 | OGA-BY 3.0 |
| `feet/armour/plate/thin` | variante feminina de `feet/armour/plate/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `arms/hands/gloves/thin` | variante feminina de `arms/hands/gloves/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `arms/armour/plate/thin` | variante feminina de `arms/armour/plate/male` (#158) | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `hat/helmet/greathelm/female` | variante feminina de `hat/helmet/greathelm/male` (#158) | OGA-BY 3.0, CC-BY 3.0, CC-BY 4.0, GPL 2.0, GPL 3.0 | OGA-BY 3.0 |

Desde a #158, o corpo, a cabeça e o cabelo vêm da pasta `aparencia/` (seção "LPC — camadas de aparência"). As peças antigas `body/bodies/*`, `head/heads/*` e `hair/*` saíram do catálogo e ficaram **sem uso** no repositório (corpo, cabeça e cabelo padrão de antes: `body/bodies/male`, `head/heads/human/male` e `hair/plain/adult`, com OGA-BY 3.0, CC-BY-SA 3.0 e GPL 3.0 no `CREDITS.csv`); apagar ou não fica com o dono. No corpo feminino, as roupas trocam pelas variantes acima (o elmo de ferro, a capa, as armas e o escudo ficam como estão).

Desde a tarefa 8.6, as peças de couro, calças, botas e capa acima também vestem os sets de cada classe (peças e cores em `docs/design/2026-12-02-valores-provisorios-boneco.md`), e as armas e o escudo também vestem as armas e escudos do nível 10.

Limitação da arte provisória: o arco não tem animação de andar no material trazido (só vieram as partes do arco com licença aceita, ver acima), então ele some enquanto o boneco anda e só aparece no tiro e no dano.

### Pipoya RPG Tileset 32×32 — tiles do mapa (provisório, pendente)

| Campo | Valor |
| --- | --- |
| Onde vai ficar | `client/assets/provisorio/pipoya/` |
| Origem | [FREE RPG Tileset 32x32, por Pipoya](https://pipoya.itch.io/pipoya-rpg-tileset-32x32) |
| Licença | Própria do autor, na página: uso comercial ou pessoal; usar e editar livremente; não redistribuir nem revender o pacote. Crédito opcional ("Pipoya", https://pipoya.itch.io/). O zip não traz arquivo de licença |
| Situação | **Pendente:** o download pelo itch.io é feito à mão pelo Lucas (o site não oferece download direto por script) |

### Tileset provisório de cor sólida (gerado no repositório)

| Campo | Valor |
| --- | --- |
| Onde está | `data/tilesets/provisorio.png` e `data/tilesets/provisorio.tsj` |
| Origem | Gerado por `tools/gerar-zonas-rascunho.cs`, no próprio repositório: sete tiles de 32×32 de cor sólida (grama, terra, água, parede, madeira, água rasa e árvore) |
| Licença | Sem ativo de terceiros; não há licença de terceiros a registrar |
| Uso | Só nos rascunhos das zonas dos Campos de Tharn, até a arte final |

### Ícones provisórios de cor sólida (gerados no repositório)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/provisorio/icones/` (`mao_principal.png`, `mao_secundaria.png`, `elmo.png`, `torso.png`, `perna.png`, `luva.png`, `bota.png`, `capa.png`, `missao.png`, `consumivel.png`, `moeda.png`) |
| Origem | Gerados por `tools/gerar-icones-provisorios.cs`, no próprio repositório: onze ícones de 32×32 de cor sólida com borda mais escura, um por espaço de equipamento, um para item de missão, um para consumível (`consumivel.png`, `#9050b0`, desde a #233) e um para moeda (`moeda.png`, `#e8b830`, desde a #237), sem ativo de terceiros |
| Licença | Sem ativo de terceiros; não há licença de terceiros a registrar |
| Uso | Só nas telas de inventário e equipamento (tarefa 5.4, `docs/tecnico/telas-de-itens.md`), até a arte final |

### Ícones provisórios de skill de cor sólida (gerados no repositório)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/provisorio/icones/skills/` (um `<id da skill>.png` para cada uma das 12 skills de classe de `data/skills.json`; as skills de monstro, sem `classId`, não têm ícone) |
| Origem | Gerados por `tools/gerar-icones-de-skills-provisorios.cs`, no próprio repositório: doze ícones de 32×32 de cor sólida com borda mais escura, na cor da classe por nível (cores em `docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md`) |
| Licença | Sem ativo de terceiros; não há licença de terceiros a registrar |
| Uso | Só na barra de skills do HUD (tarefa 4.3, `docs/tecnico/mestres-e-barra-de-skills.md`), até a arte final |

### LPC — camadas de aparência (#164, 2026-12-02)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/provisorio/lpc/aparencia/` |
| Origem | [Universal LPC Spritesheet Character Generator](https://github.com/LiberatedPixelCup/Universal-LPC-Spritesheet-Character-Generator), o mesmo commit `86a3719ee4a7e2e9fb27c7c152e29a741d3e930a` dos bonecos |
| Baixado em | 2026-12-02 |
| Licença usada | OGA-BY 3.0 (corpos, cabeças e os cabelos `plain`, `buzzcut`, `curly_short` e `page`) e CC0 (`long_straight` e `bob`). Autores e link de cada arquivo no `CREDITS.csv` da pasta do LPC |
| Uso | Aparência escolhida na criação de personagem (decisão #135) |

**Como foi feito.** O gerador do LPC guarda uma imagem-base por peça e troca as cores na hora, por paleta. O Valdren gerou os arquivos já recoloridos: corpo e cabeça saem do tom de pele `light`, e o cabelo sai da paleta base `orange`, trocando cor por cor pelas paletas `palette_definitions/body/body_ulpc.json` e `palette_definitions/hair/hair_ulpc.json` do mesmo commit. A troca só mexe nas cores da paleta; o desenho não muda. Para as animações sem linha própria no `CREDITS.csv` do gerador (por exemplo, `combat_idle` do corpo), a linha copiada é a do `idle.png` da mesma pasta, e a nota diz isso.

**Pose sentada (#258, 2026-12-04).** Cada pasta de `aparencia/` ganhou um `sit.png` (3 quadros por direção: sentado no chão, de pernas cruzadas e numa cadeira), feito do `sit.png` da mesma peça do gerador, no mesmo commit e pela mesma troca de paleta. A troca foi conferida refazendo os `walk.png` que já estavam no repositório: corpos, cabeças e os cabelos `long_straight`, `buzzcut`, `curly_short` e `page` saem idênticos; em `plain` e `bob`, só uns pixels semitransparentes fora da paleta diferem por arredondamento de 1 nível de cor. Ganharam `sit.png` do gerador, sem alteração, também as roupas, calçados, luvas e elmos do catálogo (`arms/`, `feet/`, `hat/`, `legs/` e `torso/` da tabela acima). Ficaram sem `sit.png` a capa `cape/solid` (o gerador não tem) e as armas e o escudo (não fazem sentido sentado). Prévia em `docs/arte/imagens/2026-12-04-previa-pose-sentada.png`.

**Ids para `data/appearance.json` (#155)**, com as 8 animações em cada pasta (`combat_idle`, `hurt`, `idle`, `shoot`, `slash`, `spellcast`, `thrust` e `walk`):

| Opção | Valores | Pasta |
| --- | --- | --- |
| Gênero | `male`, `female` | — |
| Tom de pele | `light`, `olive`, `taupe`, `brown` | `aparencia/corpo/<gênero>/<tom>/` e `aparencia/cabeca/<gênero>/<tom>/` |
| Penteado | `plain`, `long_straight`, `buzzcut`, `bob`, `curly_short`, `page` | `aparencia/cabelo/<penteado>/<cor>/` |
| Cor do cabelo | `black`, `dark_brown`, `chestnut`, `blonde`, `redhead`, `gray` | (idem) |

Os cabelos são os `adult` do LPC e servem nos dois gêneros. Os nomes que aparecem para o jogador (por exemplo, "Castanho" para `chestnut`) ficaram para a #155 (nomes em `data/appearance.json`) e a #157 (tela de criação).

### LPC Tile Atlas — terreno (#138, 2026-12-02)

| Campo | Valor |
| --- | --- |
| Onde está | `data/tilesets/lpc-terreno.png` (o `terrain_atlas.png` do pacote, sem alteração), `lpc-terreno.tsj` e `lpc-terreno-blocos.json` |
| Origem | [LPC Tile Atlas](https://opengameart.org/content/lpc-tile-atlas), OpenGameArt, publicado por adrix89 em 2012 |
| Baixado em | 2026-12-02 |
| Licença usada | CC-BY-SA 3.0 (exceção da arte do mundo, acima). Autores no `data/tilesets/lpc-tile-atlas-ATTRIBUTION.txt` (o `Attribution.txt` do pacote) e em `data/tilesets/CREDITS.csv` |
| Cuidado | Segundo o `Attribution.txt`, as contribuições de Casper Nilsson e de Daniel Eddeland (trigo, lavouras, cercas, milho, tomate) são só GPL 3.0, e a de Johann CHARLOT é LGPL 3. As lavouras, o trigo e as plantas do atlas ficam **sem uso** até alguém conferir peça por peça. Os blocos de `lpc-terreno-blocos.json` são da base de Lanea Zimmerman (Sharm) e das entradas de terreno do LPC |

### LPC Tile Atlas2 — objetos do mundo (#139, 2026-12-02)

| Campo | Valor |
| --- | --- |
| Onde está | `data/tilesets/lpc-construcoes.png` (`build_atlas.png`) e `lpc-objetos-diversos.png` (`obj_misk_atlas.png`), sem alteração, com os `.tsj` e o catálogo `lpc-objetos.json` |
| Origem | [LPC Tile Atlas2](https://opengameart.org/content/lpc-tile-atlas2), OpenGameArt, adrix89 |
| Baixado em | 2026-12-02 |
| Licença usada | CC-BY-SA 3.0 (exceção da arte do mundo). Autores em `data/tilesets/lpc-tile-atlas2-ATTRIBUTION.txt` e `data/tilesets/CREDITS.csv` |
| Cuidado | As contribuições de Daniel Eddeland (cercas, sacos, objetos de vila e mercado) e de Casper Nilsson são só GPL 3.0. No catálogo, os objetos com licença não conferida têm `licencaConferida: false` e não são usados (ver `docs/arte/objetos-do-mundo.md`) |

### LPC — vila de madeira: paliçada, casas, portas e decorações (2026-12-03)

Trazido para os carimbos das zonas refeitas (#146 a #151), no lugar de `cerca_madeira` e `tenda` do Atlas2, que continuam com `licencaConferida: false`: as cercas do Atlas2 são do pacote de Daniel Eddeland só em GPL, e a tenda não tem autor identificado.

| Campo | Valor |
| --- | --- |
| Onde está | `data/tilesets/lpc-vila-cercas.png`, `lpc-vila-decoracoes.png` e `lpc-casas.png`, cada um com o `.tsj`; créditos em `data/tilesets/CREDITS.csv`, `lpc-vila-decoracoes-CREDITS.txt` e `lpc-portas-CREDITS.txt` (os autores pedem que esses arquivos acompanhem as imagens) |
| Origem | [[LPC] Medieval Village Decorations](https://opengameart.org/content/lpc-medieval-village-decorations), [LPC Thatched-roof Cottage](https://opengameart.org/content/lpc-thatched-roof-cottage) e [LPC Windows & Doors](https://opengameart.org/content/lpc-windows-doors) (v2), todos de bluecarrot16 com autores LPC, no OpenGameArt |
| Baixado em | 2026-12-03 |
| Licença usada | CC-BY-SA 3.0 (exceção da arte do mundo). As decorações saem como "CC-BY-SA 3.0+"; o chalé e as portas, como "CC-BY-SA 3.0 / GPL 3.0+", e usamos a CC-BY-SA |
| Alteração | `lpc-vila-cercas.png` e `lpc-vila-decoracoes.png` sem alteração. `lpc-casas.png` é montagem: o `cottage.png` (fileiras 0 a 15), o `thatched-roof.png` (16 a 31) e cinco portas de madeira do `windows-doors.png`, cada uma descida 16 px numa célula de 32×64 para o pé da porta cair na grade (32 e 33). O desenho não muda; a montagem também fica em CC-BY-SA |
| Cuidado | Nas decorações, o poste de rua (Curt, só CC-BY 3.0) e o poço (Xenodora e Sharm, CC-BY 3.0 / GPL 3.0) ficam **sem uso**. As fontes em CC-BY 3.0 e CC0 dentro dos pacotes entram pela licença CC-BY-SA do pacote |

As pontes de tábua dos carimbos de ponte vêm do `lpc-terreno.png` que já estava no repositório (base de Sharm), nas regiões da grade de 32 px; a `ponte_madeira` do catálogo (arco, fora da grade) continua sem uso.

### LPC — fazenda: celeiros, silos, moinho e cercas (2026-12-03)

| Campo | Valor |
| --- | --- |
| Onde está | `data/tilesets/lpc-fazenda.png` e `.tsj`; créditos em `data/tilesets/CREDITS.csv` e `lpc-fazenda-CREDITS.txt` |
| Origem | [[LPC] Farm](https://opengameart.org/content/lpc-farm), de bluecarrot16, Wolthera van Hövell tot Westerflier (TheraHedwig) e Ivan Voirol, no OpenGameArt |
| Baixado em | 2026-12-03 |
| Licença usada | CC-BY 4.0 (aceita pela regra geral; não precisa da exceção CC-BY-SA) |
| Alteração | Montagem: o `barn.png` inteiro (fileiras 0 a 47) e, nas fileiras 48 a 51, o primeiro quadro do `blade.png` (pás de moinho de 128×128), usado parado no moinho abandonado dos Pastos. O desenho não muda |
| Uso | Moinho dos Pastos (#147), celeiros e cercas das Granjas (#150), feno e cercas da Vila |

### Interface: kit Kenney, fontes, logo e cenas (#140, 2026-12-02)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/interface/` e `client/assets/fontes/` |
| Origem | [UI Pack: RPG Extension](https://opengameart.org/content/ui-pack-rpg-extension) do Kenney (CC0); fontes [Cinzel](https://github.com/google/fonts/tree/main/ofl/cinzel) e [Pixelify Sans](https://github.com/google/fonts/tree/main/ofl/pixelifysans) do Google Fonts (OFL 1.1); logo e cenas feitos pelo Valdren |
| Baixado em | 2026-12-02 |
| Licença usada | CC0 (kit); OFL 1.1 (fontes, com o texto da licença ao lado de cada uma); CC-BY-SA 3.0 (cenas, que são montagens do LPC Tile Atlas) |
| Detalhes | `client/assets/interface/CREDITS.csv` e `docs/arte/interface.md` |

### LPC — camadas dos monstros humanoides e mortos-vivos (#226, 2026-12-04)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/provisorio/lpc/`: `body/bodies/skeleton`, `body/bodies/zombie`, `head/heads/skeleton/adult`, `head/heads/zombie/adult`, `hat/cloth/hood/adult`, `hat/cloth/bandana/adult`, `torso/clothes/longsleeve/longsleeve/male`, `weapon/sword/dagger` e `weapon/ranged/crossbow` |
| Origem | [Universal LPC Spritesheet Character Generator](https://github.com/LiberatedPixelCup/Universal-LPC-Spritesheet-Character-Generator), o mesmo commit `86a3719ee4a7e2e9fb27c7c152e29a741d3e930a` dos bonecos |
| Baixado em | 2026-12-04 |
| Licença usada | OGA-BY 3.0 em quase tudo; CC0 na besta; **CC-BY-SA 3.0** na cabeça de zumbi, que não existe em outra licença aceita. Autores e link de cada arquivo no `CREDITS.csv` da pasta do LPC |
| Decisão | O uso da cabeça de zumbi em CC-BY-SA 3.0 foi **aceito pelo Lucas em 2026-12-04** (#271). O teste do catálogo (`LpcPiecesTests`) aceita essa peça como exceção explícita; a lista geral de licenças aceitas não muda |
| Uso | Receitas de camadas dos monstros em `docs/arte/2026-12-04-sprites-dos-monstros.md`; no jogo desde a #271 (`appearance` de `data/monsters.json`) |

### Criaturas LPC do OpenGameArt: coelho, javali, lobo e golem (#226, 2026-12-04)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/provisorio/criaturas/` (`coelho/`, `javali/`, `lobo/`, `golem/`), com `CREDITS.csv` na pasta |
| Origem | [Reorganised LPC rabbit](https://opengameart.org/content/reorganised-lpc-rabbit), [LPC Wild Boar](https://opengameart.org/content/lpc-wild-boar), [[LPC] Wolf Animation](https://opengameart.org/content/lpc-wolf-animation) e [[LPC] Golem](https://opengameart.org/content/lpc-golem), no OpenGameArt |
| Baixado em | 2026-12-04 |
| Licença usada | OGA-BY 3.0 (coelho, lobo e golem); **CC-BY-SA 3.0** no javali, que só existe em CC-BY-SA 3.0 / GPL 3.0. O `Read Me.txt` do javali vai junto, como `criaturas/javali/LEIAME-original.txt` |
| Alteração | Nenhuma: os arquivos estão como vieram, só com outro nome. O lobo fica cinza no jogo por dessaturação em código (shader do cliente), sem mexer na imagem |
| Decisão | O uso do javali em CC-BY-SA 3.0 foi **aceito pelo Lucas em 2026-12-04** (#271), assim como o lobo cinza |
| Uso | Monstros `coelho-de-chifre`, `javali-do-campo`, `lobo-das-colinas` e `guardiao-de-pedra`, desenhados no jogo desde a #271 (ver `docs/arte/2026-12-04-sprites-dos-monstros.md`) |

### Áudio: efeitos, músicas e ambientes (#273, 2026-12-04)

| Campo | Valor |
| --- | --- |
| Onde está | `client/assets/audio/` (`efeitos/`, `musica/`, `ambiente/`), com `CREDITS.csv` na pasta |
| Origem | Pacotes do OpenGameArt: RPG Audio, Interface Sounds e Music Jingles do Kenney; 150 Combat Sound Effects (coletânea de untamedpixels com sons do Kenney e do lentikula); sons de StarNinjas, Ogrebane, artisticdude, JaggedStone, rubberduck, thebardofblasphemy e Quitschie; músicas de SubspaceAudio (Juhani Junkala), Tsorthan Grove e CleytonKauffman; ambientes de Kresiek The Furry e isaiah658. Lista completa em `docs/arte/2026-12-04-sons.md` |
| Baixado em | 2026-12-04 |
| Licença usada | **CC0** em todos os 52 arquivos. Músicas só em CC-BY 3.0 ficaram de fora, pela regra acima |
| Alteração | Os `.wav` têm o pico normalizado para -3 dBFS. Dano levado, morte do jogador e subir de nível são trechos recortados de arquivos maiores. Os `.ogg` estão como vieram |
| Uso | Tabela de evento e de zona em `data/sons.json` (provisória) |
