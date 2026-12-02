# Licenças de arte e áudio de terceiros

Registro obrigatório pelo `AGENTS.md`: todo ativo de terceiros entra só com licença que permita uso comercial, com origem e licença anotadas aqui. Ativo sem registro aqui não entra no repositório.

## Regra de licença (decidida em 2026-12-01)

- **Aceitas:** CC0, OGA-BY 3.0 ou 4.0, CC-BY 4.0, e licenças próprias do autor que permitam uso comercial em jogo.
- **Evitadas:** CC-BY-SA e GPL (obrigações de compartilhamento num jogo comercial fechado) e CC-BY 3.0 sozinha (cláusula contra DRM, que pode complicar a Steam).
- Quando uma peça tem várias licenças alternativas, o Valdren usa a mais permissiva da lista acima.
- **Crédito:** OGA-BY e CC-BY exigem atribuição. Antes do primeiro teste com os amigos, o jogo precisa de uma tela de créditos que liste os autores dos arquivos `CREDITS.csv` desta pasta.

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

O movimento é em 8 direções (plano técnico, item 1) e o LPC tem 4. Na diagonal, o boneco usa a direção horizontal mais próxima, como é comum em jogos com sprites de 4 direções.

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
| Origem | Gerado por `tools/gerar-zonas-rascunho.cs`, no próprio repositório: cinco tiles de 32×32 de cor sólida (grama, terra, água, parede, madeira) |
| Licença | Sem ativo de terceiros; não há licença de terceiros a registrar |
| Uso | Só nos rascunhos das zonas (Vila de Tharn e Pastos do Moinho), até a arte final |
