# Boneco em camadas

Tarefa 5.3 (#62). Os jogadores deixam de ser um círculo e passam a ser um boneco em camadas: corpo, cabeça e cabelo padrão mais as peças equipadas, montado a partir do `EntityAppearance` (tarefa 5.2: 8 ids na ordem de `EquipmentSlot`). A arte é a **provisória** do LPC (`client/assets/provisorio/lpc/`, licenças em `docs/arte/licencas.md`). Este documento também fixa o **formato que a arte final precisa seguir**, fechando o risco do boneco em camadas apontado no plano técnico (`docs/tecnico/2026-11-30-como-construir.md`). Monstros e NPCs continuam com o círculo (sprites deles ficam fora desta tarefa).

Os números (tempos, ponto de apoio, peças e cores) são **provisórios**: `docs/design/2026-12-02-valores-provisorios-boneco.md`. O protocolo não muda (versão 11) e o servidor só ganha o campo `visual` no carregador compartilhado de `data/items.json`.

## Onde está o código

Lógica sem motor de jogo, em `src/Valdren.Shared/Appearance/` (testes em `tests/Valdren.Tests/CharacterLayersTests.cs` e `LpcPiecesTests.cs`):

- `SpriteFacing.cs`: as 4 direções e a regra 8 → 4 (`SpriteFacingRules`).
- `CharacterAnimation.cs`: as animações, a folha de cada uma e os tempos (`CharacterAnimations`).
- `LpcSheet.cs`: uma folha (caminho, quadro, quadros por linha, linhas) e o deslocamento do quadro grande.
- `LpcPiece.cs`: uma peça (id, tipo, camadas, tipo de arma).
- `LpcPieces.cs`: o catálogo das peças LPC usadas, as peças base e o tipo aceito em cada espaço.
- `LayerOrder.cs`: a ordem das camadas por direção.
- `CharacterLayers.cs`: a montagem a partir dos 8 ids e do `GameData`.
- `CharacterAnimator.cs`: o quadro por animação, direção e tempo; o fim das animações de uma vez; o ponto de apoio.
- `AttackAnimations.cs`: a animação de ataque básico e de skill pela arma.

Cliente (Godot, conferido à mão):

- `client/LpcTextures.cs`: cache das texturas, lidas do PNG cru em `res://assets/provisorio/lpc/` (`FileAccess.GetFileAsBytes` + `Image.LoadPngFromBuffer`, sem depender do import do editor). Arquivo ausente ou ilegível: um erro no log por caminho e a camada fica oculta.
- `client/LayeredCharacter.cs`: um `Sprite2D` por camada (região, sem centralizar, escala 1, filtro nearest herdado do projeto), todos com o mesmo relógio de animação.
- `client/EntityAvatar.cs`: o boneco de qualquer entidade; o jogador tem um `LayeredCharacter` filho, monstro e NPC desenham o círculo.
- `client/Main.cs`: `EntityAppearance`, `SkillUsed`, `EntityDamaged` e `EntityDied`.
- `client/Main.tscn`: Y-sort no nó `World/Avatars` (quem está mais abaixo desenha por cima).

## Formato que a arte final precisa seguir

**Proposta** para a arte final (decisão de arte pendente, questão 5 de `docs/proximos-passos.md`). É o formato do LPC, que o código já lê; seguindo-o, a troca de arte é só trocar arquivos e o catálogo.

- **Quadro:** 64×64 px, quadrado. Os **pés** ficam na coluna 32 e na linha 60 do quadro; esse ponto é posto no **centro do tile** de 32×32 (`CharacterAnimator.FootAnchorX`, `FootAnchorY`, provisórios). O alto da cabeça fica perto da linha 14 (46 px acima dos pés, `HeadTopAboveFeet`), onde o nome e os números de dano se apoiam.
- **Escala:** 1 (sem ampliar nem reduzir), filtro nearest, posições inteiras (configuração do projeto).
- **Direções:** 4 linhas por folha, nesta ordem: 0 cima, 1 esquerda, 2 baixo, 3 direita (`SpriteFacing`). Folha de uma linha só (hoje, a `hurt`) serve para as 4 direções.
- **Uma imagem por animação**, com os quadros lado a lado:

| Animação (folha) | Quadros | Linhas | Uso no jogo | Tempo (provisório) |
| --- | --- | --- | --- | --- |
| `walk` | 9 (o 0 é de pé) | 4 | parado (quadro 0) e andar (1 a 8 em laço) | 100 ms por quadro |
| `slash` | 6 | 4 | golpe (espada, maça, sem arma) | 70 ms por quadro, uma vez |
| `thrust` | 8 | 4 | estocada (lança, ataque básico do cajado) | 70 ms por quadro, uma vez |
| `shoot` | 13 | 4 | tiro (arco) | 70 ms por quadro, uma vez |
| `spellcast` | 7 | 4 | magia (skill de cajado e sem arma) | 70 ms por quadro, uma vez |
| `hurt` | 6 | 1 | reação ao dano (quadros 0 e 1) e morte (inteira, para no último) | 100 ms por quadro |

- **Quadros grandes:** ataques de arma podem usar quadros de 128 ou 192 px (as armas "oversize" do LPC), com o mesmo número de quadros e de linhas. O quadro grande fica **centrado** no quadro de 64: deslocamento de `-(tamanho - 64) / 2` px nos dois eixos (`LpcSheet.Offset`). O quadro grande avança junto com o corpo (mesma coluna no mesmo tempo).
- **Camadas e ordem de desenho** (de trás para a frente, `LayerOrder`), hoje igual nas 4 direções: capa (trás) < arma (trás) < escudo (trás) < corpo < perna < bota < torso < luva < cabeça < cabelo < elmo < capa (frente) < escudo (frente) < arma (frente). Botas ficam por cima da calça. A tabela é por direção para a arte final poder mudar a ordem numa direção só.
- **Partes de trás e da frente:** capa, arma e escudo têm duas camadas: a de trás (`bg`) é desenhada antes do corpo e a da frente (`fg`) depois. Em cada direção, o desenho de cada parte já mostra só o que fica atrás ou na frente do corpo (por exemplo, olhando para cima, a capa aparece quase toda na parte da frente). As outras peças têm uma camada só.
- **Animação sem folha esconde a camada** enquanto ela toca (uma arma sem `spellcast` some durante a magia).
- **Nomes de pastas propostos para a arte final:** `<tipo>/<peça>/<camada>/<animação>.png`, com `<tipo>` entre `corpo`, `cabeca`, `cabelo`, `perna`, `bota`, `torso`, `luva`, `elmo`, `capa`, `escudo` e `arma`; `<camada>` `unica`, `tras` ou `frente`; `<animação>` o nome da folha da tabela acima (por exemplo `arma/espada-longa/frente/slash.png`). Com um layout único, o catálogo deixa de ser escrito à mão e pode ser lido das pastas.

## Peça de um item (`visual`)

Cada equipamento pode ter `visual` em `data/items.json` (formato e mensagens em `docs/tecnico/formato-de-dados.md`): `piece`, o id da peça no catálogo, e `modulate`, uma cor `#RRGGBB` multiplicada em todas as camadas da peça (a mesma peça pode servir a dois itens com cores diferentes, como o cajado e o cetro). O carregador recusa peça fora do catálogo e peça de tipo que não serve no espaço do item (arma na mão principal, escudo na secundária, e assim por diante).

## O catálogo LPC (adaptador provisório)

Os arquivos LPC trazidos não têm um layout único: as roupas usam `<peça>/<animação>.png`, mas a espada usa `universal/<animação>/{bg,fg}.png` e `attack_slash/{bg,fg}.png` (quadro de 128), o cajado `{background,foreground}/<animação>/simple.png`, o arco `universal/{background,foreground}/<animação>.png` mais a flecha em outra pasta, e o escudo `bg/<animação>.png` e `fg/male/<animação>/crusader.png`. O `LpcPieces`, em código, é o **adaptador**: diz, para cada peça, o tipo, as camadas e o caminho, o quadro, os quadros e as linhas de cada folha. O teste `LpcPiecesTests` lê a largura e a altura de cada PNG pelo cabeçalho IHDR e confere com o catálogo; confere também que toda peça de roupa tem as 6 animações, que os itens de `data/items.json` usam peças do catálogo do tipo do espaço e que toda folha tem linha em `CREDITS.csv` com licença aceita. Quando a arte final entrar no formato acima, o catálogo vira leitura de pasta.

Peças no catálogo hoje: a base (`body/bodies/male`, `head/heads/human/male`, `hair/plain/adult`) e as usadas pelos itens (tabelas em `docs/design/2026-12-02-valores-provisorios-boneco.md`). Além das roupas da 5.3 (`torso/armour/leather/male`, `legs/pantaloons/male`, `feet/boots/basic/male`, o elmo `hat/helmet/kettle/adult`, a luva `arms/hands/gloves/male` e a capa `cape/solid`), a tarefa 8.6 trouxe para os sets a cota de malha `torso/chainmail/male`, as placas `torso/armour/plate/male`, `legs/armour/plate/male`, `feet/armour/plate/male` e `arms/armour/plate/male`, e o elmo `hat/helmet/greathelm/male`. Todos os 8 espaços têm peça e item.

## Montagem

`CharacterLayers.Compose(ids, data)` devolve as camadas: as 3 da base sempre e, para cada espaço com item que tem `visual`, as camadas da peça com a cor. Espaço vazio (`""`), id desconhecido, item sem `visual` ou peça de tipo que não serve no espaço não geram camada: o corpo aparece sem a peça. Lista com menos de 8 ids conta os espaços que faltam como vazios (não lança). A ordem de desenho de cada direção sai de `LayerOrder`; dentro da mesma posição, vale a ordem da peça (a flecha fica na frente do arco). O boneco é refeito na hora a cada `EntityAppearance`, para o próprio jogador e para os outros; a aparência que chega antes do boneco é guardada e aplicada quando ele é criado. Na troca de zona e na volta ao login, bonecos e aparências guardadas são limpos.

## Direção

`SpriteFacingRules.FromDelta(dx, dy, atual)`: deslocamento zero mantém a direção; `|dx| >= |dy|` dá esquerda ou direita pelo sinal de `dx` (**na diagonal ganha a horizontal**, como em `docs/arte/licencas.md`); senão cima (`dy < 0`) ou baixo. `FromDirection` aplica a mesma regra às 8 direções do movimento. O boneco vira a cada passo (pelo delta do tile) e ao atacar ou usar skill (pelo delta até o alvo ou o ponto).

## Animações

- **Parado** sem passo; **andar** durante o passo, com 60 ms de folga depois do fim de um passo para o seguinte emendar sem voltar ao quadro parado (`EntityAvatar.WalkGraceSeconds`, provisório).
- **Ataque básico** no `EntityDamaged`, para o atacante, se ele não estiver no meio de um ataque ou skill (a skill chega antes, pelo `SkillUsed`, e o dano dela não reinicia a animação).
- **Skill** no `SkillUsed`, para quem usou, virado para o alvo ou para o tile do ponto.
- **Reação ao dano** no alvo: clareia o boneco por 0,15 s e, se ele não está atacando, toca os quadros 0 e 1 da `hurt`.
- **Morte** (`EntityDied`): a `hurt` inteira, parada no último quadro, com o esmaecer de 40 % já usado antes.
- Depois de uma animação de uma vez, o boneco volta a parado ou andar.

Ataque por arma (`AttackAnimations`; depende só da arma porque o cliente não sabe a classe dos outros jogadores):

| Arma | Ataque básico | Skill |
| --- | --- | --- |
| Espada, maça | golpe (`slash`) | golpe (`slash`) |
| Lança | estocada (`thrust`) | estocada (`thrust`) |
| Arco | tiro (`shoot`) | tiro (`shoot`) |
| Cajado (e cetro) | estocada (`thrust`) | magia (`spellcast`) |
| Sem arma | golpe (`slash`) | magia (`spellcast`) |

Todas as animações de ataque terminam antes do ataque básico mais rápido das classes (conferido em `CharacterLayersTests`).

## Limitações conhecidas

- **Arco sem andar:** o material de licença aceita não traz a animação de andar do arco; ele some enquanto o boneco anda e aparece no tiro e no dano.
- **Espada sem estocada, tiro e magia; cajado sem golpe e tiro:** a arma sumiria nessas animações, mas o mapeamento de ataque por arma nunca as pede para essas armas (`CharacterLayersTests` confere que a animação de ataque e de skill de cada arma do catálogo tem folha).
- **Dano usa o começo da queda:** a `hurt` do LPC é a queda inteira; a reação ao dano usa só os dois primeiros quadros, que leem como recuo.
- **Ponto de apoio a conferir:** os pés na linha 60 do quadro é uma estimativa; conferir no teste manual e ajustar a constante.
- **Export:** o cliente lê os PNG crus de `res://assets/provisorio/lpc/`. No editor funciona; num export, os PNG precisam entrar no pacote como arquivos (filtro de exportação de recursos que não são importados), o que fica para quando houver export.
- **Corpo único:** todos os jogadores usam o mesmo corpo, cabeça e cabelo; a escolha de aparência na criação foi decidida em 2026-12-02 (#135: gênero, pele, penteado e cor do cabelo) e entra pelas #155 (servidor) e #158. Desde a #155, o `EntityAppearance` já leva o `Look` de cada jogador (ver `docs/tecnico/equipamento.md`) e `AppearancePaths` (`src/Valdren.Shared/Appearance/`) dá as pastas LPC de corpo, cabeça e cabelo de uma aparência; o desenho continua com o corpo único até a #158.
