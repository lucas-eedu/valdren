# Tileset de terreno LPC

Tarefa #138 (2026-12-02). O tileset `data/tilesets/lpc-terreno.tsj` usa a imagem inteira do LPC Tile Atlas (`lpc-terreno.png`, 1024×1024, 32 colunas, 1024 tiles de 32×32). Licença e cuidados em `docs/arte/licencas.md`.

## Blocos de transição

O terreno LPC vem em **blocos de 3×6 tiles**. Cada bloco é um terreno (terra, água, areia...) com bordas recortadas:

- linhas 0 e 1, colunas 1 e 2: os quatro **cantos internos**, usados quando só uma diagonal está fora do terreno;
- linhas 2 a 4: o **contorno 3×3**, com os quatro cantos, as quatro bordas e o miolo no centro;
- linha 5: **variações do miolo**, para quebrar a repetição. Nos blocos de água, a linha 5 traz pedras e estrelas-do-mar, então só o miolo é usado.

A maior parte dos blocos tem fundo **transparente** e vai numa camada por cima da grama (`chao_2` no formato v2, #141). O `agua_na_grama` é **opaco**: já desenha a grama em volta da água.

`data/tilesets/lpc-terreno-blocos.json` lista os 12 blocos com o id de cada tile por papel (`canto_sup_esq`, `borda_sup`, `miolo`, `interno_falta_inf_dir` e os demais), para o gerador de zonas (#144) montar as transições sozinho:

| Bloco | Uso | Bloqueia |
| --- | --- | --- |
| `grama` | grama base; as variações do miolo cobrem o chão | não |
| `grama_florida` | manchas de grama com flores | não |
| `terra` | caminhos, estradas e praça | não |
| `terra_escura` | lama, terra pisada, acampamento | não |
| `terra_vermelha` | terra arada e queimada (Granjas) | não |
| `areia` | margem de rio e vau | não |
| `agua_na_grama` | rios e lagos com margem de grama | sim |
| `agua_borda_terra` | poças e lagos com margem de terra | sim |
| `buraco` | buracos e covas | sim |
| `lava` | reservado, fora da região 1–10 | sim |
| `cascalho_escuro` | cinzas, chão queimado, pedregulho de colina | não |
| `mata_escura` | chão de mata fechada (Orla da Mata) | não |

**Regra de escolha do tile**, para uma célula dentro do terreno, olhando os 8 vizinhos:
1. Sem vizinho em cima e sem vizinho à esquerda: canto superior esquerdo. Da mesma forma para os outros três cantos.
2. Faltando só o vizinho de cima: borda superior. Da mesma forma para as outras três bordas.
3. Com os quatro lados cheios mas faltando uma diagonal: o canto interno daquela diagonal.
4. Com tudo cheio: miolo ou uma das variações.

O terreno precisa ter **pelo menos 2 tiles de largura** em toda parte, porque o bloco não tem peça para faixa de 1 tile.

## No Tiled

Cada bloco também é um **conjunto Wang de canto** no tileset, com duas cores: o terreno e o fundo (o tile transparente 136, ou a grama no `agua_na_grama`). No ajuste à mão (modo misto, #137), o pincel de terreno do Tiled escolhe as bordas sozinho.

## Colisão

Os tiles dos blocos `agua_na_grama`, `agua_borda_terra`, `buraco` e `lava` têm a propriedade `colide` (bool, verdadeira): contorno, miolo e cantos internos. A borda de água também bloqueia, então o jogador para meio tile antes da água, como esperado. O formato v2 (#141) usa essa propriedade para montar a grade de colisão.

## O que falta

- **Água animada:** o atlas não tem quadros de animação. A água fica parada até entrar um pacote LPC de água animada.
- Penhascos e desníveis (Colinas do Vigia) vêm dos blocos de rocha do atlas e do pacote de objetos (#139).
