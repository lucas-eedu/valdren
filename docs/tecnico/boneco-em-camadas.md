# Boneco em camadas

Tarefa 5.3 (#62). Os jogadores deixam de ser um círculo e passam a ser um boneco em camadas: corpo, cabeça e cabelo da aparência escolhida na criação (desde a #158) mais as peças equipadas, montado a partir do `EntityAppearance` (tarefa 5.2: 8 ids na ordem de `EquipmentSlot`; desde a #155, também o `Look`). A arte é a **provisória** do LPC (`client/assets/provisorio/lpc/`, licenças em `docs/arte/licencas.md`). Este documento também fixa o **formato que a arte final precisa seguir**, fechando o risco do boneco em camadas apontado no plano técnico (`docs/tecnico/2026-11-30-como-construir.md`). Desde a #221, os NPCs `pessoa` com `appearance` em `data/npcs.json` também usam o boneco (seção "NPCs" abaixo). Desde a #271, os monstros com `appearance` em `data/monsters.json` usam o boneco ou uma criatura em folha própria (seção "Monstros" abaixo).

Os números (tempos, ponto de apoio, peças e cores) são **provisórios**: `docs/design/2026-12-02-valores-provisorios-boneco.md`. A tarefa 5.3 não mudou o protocolo (na época, versão 11; a atual fica em `Protocol.Version`) e o servidor só ganhou o campo `visual` no carregador compartilhado de `data/items.json`.

## Onde está o código

Lógica sem motor de jogo, em `src/Valdren.Shared/Appearance/` (testes em `tests/Valdren.Tests/CharacterLayersTests.cs` e `LpcPiecesTests.cs`):

- `SpriteFacing.cs`: as 4 direções e a regra 8 → 4 (`SpriteFacingRules`).
- `CharacterAnimation.cs`: as animações, a folha de cada uma e os tempos (`CharacterAnimations`).
- `LpcSheet.cs`: uma folha (caminho, quadro, quadros por linha, linhas) e o deslocamento do quadro grande.
- `LpcPiece.cs`: uma peça (id, tipo, camadas, tipo de arma, se esconde o cabelo).
- `LpcPieces.cs`: o catálogo das peças LPC usadas (aparência, roupas com as variantes do corpo feminino, armas), as peças padrão, a variante por corpo (`VariantFor`) e o tipo aceito em cada espaço.
- `LayerOrder.cs`: a ordem das camadas por direção.
- `CharacterLayers.cs`: a montagem a partir dos 8 ids, do `CharacterLook` e do `GameData`, e a do NPC (`ComposeNpc`, a partir do `NpcAppearance`).
- `CharacterAnimator.cs`: o quadro por animação, direção e tempo; o fim das animações de uma vez; o ponto de apoio.
- `AttackAnimations.cs`: a animação de ataque básico e de skill pela arma.
- `MonsterLayers.cs`, `CreatureSheets.cs`, `CreatureAnimator.cs` e `MonsterVisuals.cs` (#271): a montagem do monstro em camadas, o catálogo e o quadro das criaturas e a escolha do desenho do monstro (testes em `MonsterLayersTests.cs`, `CreatureSheetsTests.cs`, `CreatureAnimatorTests.cs` e `MonsterVisualsTests.cs`).

Cliente (Godot, conferido à mão):

- `client/LpcTextures.cs`: cache das texturas, lidas do PNG cru em `res://assets/provisorio/lpc/` (`FileAccess.GetFileAsBytes` + `Image.LoadPngFromBuffer`, sem depender do import do editor). Sem o PNG cru (no cliente exportado só vai a versão importada), usa a textura importada (`ResourceLoader.Exists` + `GD.Load<Texture2D>`). Arquivo ausente nos dois caminhos, ou PNG cru ilegível: um erro no log por caminho e a camada fica oculta.
- `client/LayeredCharacter.cs`: um `Sprite2D` por camada (região, sem centralizar, escala 1, filtro nearest herdado do projeto), todos com o mesmo relógio de animação.
- `client/CreatureSprite.cs` (#271): a criatura em folha própria, um `Sprite2D` com o recorte do quadro, os pés na origem do nó e o shader de dessaturação. As folhas vêm de `LpcTextures.GetCreature` (`res://assets/provisorio/criaturas/`).
- `client/EntityAvatar.cs`: o boneco de qualquer entidade; o jogador, o NPC `pessoa` com aparência e o monstro em camadas têm um `LayeredCharacter` filho, a criatura tem um `CreatureSprite`, o quadro de avisos desenha uma placa e os demais (monstro sem aparência ou sem arte, item de coleta, NPC sem aparência) desenham o círculo.
- `client/Main.cs`: `EntityAppearance`, `SkillUsed`, `EntityDamaged` e `EntityDied`; no `EntitySpawned` de NPC, acha o NPC pelo nome (`GameData.TryGetNpcByName`).
- `client/Main.tscn`: Y-sort nos nós `World`, `World/ZoneView` e `World/Avatars` (quem está mais abaixo desenha por cima). Desde a #142, os bonecos e as células da camada `objetos` da zona entram na mesma ordenação por Y (ver `docs/tecnico/formato-de-zona.md`); o nome e o marcador de missão ficam com `ZIndex` 7, por cima da camada `acima`.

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
| `sit` | 3 | 4 | sentado no chão (só o quadro 0, `CharacterAnimations.SitFrame`), o dono de loja aberta, desde a #272 | sem tempo (quadro fixo) |

- **Quem tem a `sit`:** só corpo, cabeça e cabelo (`aparencia/`) e as roupas (torso, perna, bota, luva e elmo). Capa, escudo, armas e as peças dos monstros não têm a folha, e por isso somem com o boneco sentado (`CharacterComposition.Visible`).

- **Quadros grandes:** ataques de arma podem usar quadros de 128 ou 192 px (as armas "oversize" do LPC), com o mesmo número de quadros e de linhas. O quadro grande fica **centrado** no quadro de 64: deslocamento de `-(tamanho - 64) / 2` px nos dois eixos (`LpcSheet.Offset`). O quadro grande avança junto com o corpo (mesma coluna no mesmo tempo).
- **Camadas e ordem de desenho** (de trás para a frente, `LayerOrder`), hoje igual nas 4 direções: capa (trás) < arma (trás) < escudo (trás) < corpo < perna < bota < torso < luva < cabeça < cabelo < elmo < capa (frente) < escudo (frente) < arma (frente). Botas ficam por cima da calça. A tabela é por direção para a arte final poder mudar a ordem numa direção só.
- **Partes de trás e da frente:** capa, arma e escudo têm duas camadas: a de trás (`bg`) é desenhada antes do corpo e a da frente (`fg`) depois. Em cada direção, o desenho de cada parte já mostra só o que fica atrás ou na frente do corpo (por exemplo, olhando para cima, a capa aparece quase toda na parte da frente). As outras peças têm uma camada só.
- **Animação sem folha esconde a camada** enquanto ela toca (uma arma sem `spellcast` some durante a magia).
- **Nomes de pastas propostos para a arte final:** `<tipo>/<peça>/<camada>/<animação>.png`, com `<tipo>` entre `corpo`, `cabeca`, `cabelo`, `perna`, `bota`, `torso`, `luva`, `elmo`, `capa`, `escudo` e `arma`; `<camada>` `unica`, `tras` ou `frente`; `<animação>` o nome da folha da tabela acima (por exemplo `arma/espada-longa/frente/slash.png`). Com um layout único, o catálogo deixa de ser escrito à mão e pode ser lido das pastas.

## Peça de um item (`visual`)

Cada equipamento pode ter `visual` em `data/items.json` (formato e mensagens em `docs/tecnico/formato-de-dados.md`): `piece`, o id da peça no catálogo, e `modulate`, uma cor `#RRGGBB` multiplicada em todas as camadas da peça (a mesma peça pode servir a dois itens com cores diferentes, como o cajado e o cetro). O carregador recusa peça fora do catálogo e peça de tipo que não serve no espaço do item (arma na mão principal, escudo na secundária, e assim por diante).

## O catálogo LPC (adaptador provisório)

Os arquivos LPC trazidos não têm um layout único: as roupas usam `<peça>/<animação>.png`, mas a espada usa `universal/<animação>/{bg,fg}.png` e `attack_slash/{bg,fg}.png` (quadro de 128), o cajado `{background,foreground}/<animação>/simple.png`, o arco `universal/{background,foreground}/<animação>.png` mais a flecha em outra pasta, e o escudo `bg/<animação>.png` e `fg/male/<animação>/crusader.png`. O `LpcPieces`, em código, é o **adaptador**: diz, para cada peça, o tipo, as camadas e o caminho, o quadro, os quadros e as linhas de cada folha. O teste `LpcPiecesTests` lê a largura e a altura de cada PNG pelo cabeçalho IHDR e confere com o catálogo; confere também que toda peça de roupa tem as 6 animações, que os itens de `data/items.json` usam peças do catálogo do tipo do espaço e que toda folha tem linha em `CREDITS.csv` com licença aceita. Quando a arte final entrar no formato acima, o catálogo vira leitura de pasta.

Peças no catálogo hoje:

- **Aparência** (#164, #158): 8 corpos `aparencia/corpo/<gênero>/<pele>`, 8 cabeças `aparencia/cabeca/<gênero>/<pele>` e 36 cabelos `aparencia/cabelo/<penteado>/<cor>`, com o id igual à pasta que `AppearancePaths` devolve. Os valores LPC que geram essas peças ficam em constantes do `LpcPieces` (os mesmos de `data/appearance.json`); um teste confere que toda combinação de `data/appearance.json` tem peça do tipo certo. As peças padrão (`DefaultBody`, `DefaultHead`, `DefaultHair`) são as de `CharacterLookDefaults.Look`: `aparencia/corpo/male/light`, `aparencia/cabeca/male/light` e `aparencia/cabelo/plain/chestnut`.
- **Roupas e armas** usadas pelos itens (tabelas em `docs/design/2026-12-02-valores-provisorios-boneco.md`). Além das roupas da 5.3 (`torso/armour/leather/male`, `legs/pantaloons/male`, `feet/boots/basic/male`, o elmo `hat/helmet/kettle/adult`, a luva `arms/hands/gloves/male` e a capa `cape/solid`), a tarefa 8.6 trouxe para os sets a cota de malha `torso/chainmail/male`, as placas `torso/armour/plate/male`, `legs/armour/plate/male`, `feet/armour/plate/male` e `arms/armour/plate/male`, e o elmo `hat/helmet/greathelm/male`. Todos os 8 espaços têm peça e item.
- **Variantes do corpo feminino** (#158): `torso/armour/leather/female`, `torso/chainmail/female`, `torso/armour/plate/female`, `legs/pantaloons/thin`, `legs/armour/plate/thin`, `feet/boots/basic/thin`, `feet/armour/plate/thin`, `arms/hands/gloves/thin`, `arms/armour/plate/thin` e `hat/helmet/greathelm/female`, cada uma com o tipo e a camada da variante `male`. Os itens de `data/items.json` continuam apontando para a variante `male`; a troca é feita na montagem.

As peças antigas de corpo, cabeça e cabelo (`body/bodies/*`, `head/heads/*`, `hair/*`) saíram do catálogo; os arquivos ficam no repositório, sem uso.

## Montagem

`CharacterLayers.Compose(ids, look, data)` devolve as camadas, nesta ordem de montagem: corpo, cabeça, cabelo e, para cada espaço com item que tem `visual`, na ordem de `EquipmentSlot`, as camadas da peça com a cor. `Compose(ids, data)` é o atalho com `look` nulo.

- **Aparência:** o `look` passa por `CharacterLooks.Sanitize` (nulo vira `CharacterLookDefaults.Look`; id desconhecido ou de outra opção vira o padrão da opção, sem lançar). As pastas saem de `AppearancePaths.Body/Head/Hair`; pasta nula ou sem peça no catálogo usa a peça padrão do tipo. Sem dados (`data` nulo), as três peças padrão e o look padrão. A aparência usada fica em `CharacterComposition.Look`.
- **Variante do corpo:** cada peça de equipamento passa por `LpcPieces.VariantFor(peça, lpc do gênero)`; no corpo `female`, as roupas da lista acima trocam pela variante; as outras (elmo de ferro, capa, armas e escudo) ficam como estão. O `PieceId` da camada é o da variante usada.
- **Elmo e cabelo:** peça com `HidesHair` (os três elmos: `hat/helmet/kettle/adult`, `hat/helmet/greathelm/male` e `hat/helmet/greathelm/female`) tira as camadas do cabelo.
- **Equipamento:** espaço vazio (`""`), id desconhecido, item sem `visual` ou peça de tipo que não serve no espaço não geram camada: o corpo aparece sem a peça. Lista com menos de 8 ids conta os espaços que faltam como vazios (não lança).

A ordem de desenho de cada direção sai de `LayerOrder`; dentro da mesma posição, vale a ordem da peça (a flecha fica na frente do arco). O boneco é refeito na hora a cada `EntityAppearance` (espaços e `Look`), para o próprio jogador e para os outros; a aparência que chega antes do boneco é guardada inteira e aplicada quando ele é criado. Na troca de zona e na volta ao login, bonecos e aparências guardadas são limpos.

**Um só código de montagem no cliente:** `CharacterLayers.Compose`, `CharacterLayers.ComposeNpc` e `LpcTextures.Get` só são chamados em `client/LayeredCharacter.cs`. As telas de seleção e de criação (#156, #157) já desenham o boneco com um `LayeredCharacter` (um `Node2D` filho de um `Control`, com a origem nos pés): a seleção com `SetAppearance(VisibleEquipment, Look)` do `CharacterSummary`, e a criação com `SetAppearance(StartingAppearance.Slots(classe), look)`, isto é, o set inicial da classe marcada e o `Look` escolhido, sem montar camadas por conta própria.

## NPCs

Desde a #221. Valores provisórios em `docs/design/2026-12-03-valores-provisorios-aparencia-dos-npcs.md`; formato do campo em `docs/tecnico/formato-de-dados.md`.

- **Como o cliente acha o NPC:** pelo nome que chega no `EntitySpawned` (`GameData.TryGetNpcByName`, comparação exata), como já faz com os monstros. O protocolo não muda.
- **NPC `pessoa` com `appearance`:** `EntityAvatar` cria um `LayeredCharacter` e chama `SetNpcAppearance`, que monta com `CharacterLayers.ComposeNpc(appearance, data)`. A montagem é a mesma do jogador: look saneado por `CharacterLooks.Sanitize`; corpo, cabeça e cabelo do look; as peças na ordem dos espaços de `EquipmentSlot` (pelo tipo de cada uma, não pela ordem do arquivo); variante do corpo feminino; elmo tirando o cabelo; a peça de arma vira `CharacterComposition.Weapon`. Peça desconhecida, de tipo base ou de tipo repetido é ignorada sem lançar (o carregador já recusa). O boneco fica parado e virado para baixo, com o nome e o marcador de missão acima da cabeça.
- **Sem `EntityAppearance`:** o servidor não manda aparência de NPC, e `EntityAvatar.SetAppearance` só vale para jogador: nada troca o boneco de um NPC.
- **Quadro de avisos (`kind: "quadro"`):** sem boneco nem círculo; o `EntityAvatar` desenha uma placa de madeira em código (tábua, dois postes e dois papéis, cores sólidas provisórias). O `TopHeight` é o topo da placa, para o nome, o marcador e os números flutuantes ficarem logo acima.
- **Fallback:** NPC `pessoa` sem `appearance`, ou cujo nome não está nos dados, continua com o círculo verde (`EntityAvatar.NpcColor`, que também é a cor do NPC no minimapa).

## Monstros

Desde a #271. Formato do campo `appearance` de `data/monsters.json` em `docs/tecnico/formato-de-dados.md`; valores provisórios em `docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md`; arte e licenças em `docs/arte/2026-12-04-sprites-dos-monstros.md`.

- **Escolha do desenho:** `MonsterVisuals.Resolve(monstro)` dá boneco em camadas, criatura ou círculo. O cliente acha o monstro pelo nome do `EntitySpawned` (`GameData.TryGetMonsterByName`) e passa o `MonsterData` ao `EntityAvatar.Setup`.
- **Boneco em camadas** (humanoides e mortos-vivos): `MonsterLayers.Compose` monta o corpo e a cabeça dados (o esqueleto, o zumbi ou o corpo da aparência) e as peças na ordem do arquivo, **sem cabelo, sem variante feminina e podendo repetir o tipo** (camisa por baixo do gibão: dentro da mesma posição da pilha vale a ordem do arquivo). O `LayeredCharacter.SetComposition` desenha. O ataque básico e a skill tocam a animação do `attack` da aparência (`MonsterVisuals.AttackAnimation`); o dano toca o `Hurt` e, com vida 0, a morte (`Die`).
- **Criatura em folha própria** (coelho, javali, lobo e golem): o catálogo `CreatureSheets` recorta cada folha em faixas por animação (`Idle`, `Walk`, `Attack` e, menos no coelho, `Die`) e direção, com o ponto dos pés em cada faixa. O `CreatureAnimator` dá o quadro (os mesmos tempos do boneco) e o `CreatureSprite` desenha com os **pés na origem do nó**: a criatura maior que um tile, como o golem (quadro de ataque de 64×96), cresce para cima, e o nome fica acima do topo da folha (`CreatureSheet.TopAboveFeet`). Com `grayscale`, um shader troca a cor pela luminância antes do `modulate` (o lobo cinza).
- **Golpe a distância** (#229): `MonsterVisuals.ProjectileFor` (ataque mágico dá magia; `shoot` e `thrust` dão perfuração; o resto, impacto), lido pelo `EntityAvatar.BasicProjectile`. A arma desenhada não conta: o `EntityAvatar.Weapon` continua `null` no monstro, e o golpe da skill de monstro não muda.
- **Reserva no círculo:** monstro sem `appearance`, com corpo ou cabeça inválidos, com criatura desconhecida ou sem textura (`HasArt` falso depois de montar) fica com o círculo de cor, que avança ao atacar.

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

- **Arco sem andar:** o material de licença aceita não traz a animação de andar do arco; ele some enquanto o boneco anda e aparece no tiro e no dano. Como o boneco parado usa o quadro 0 da folha `walk`, o arco também não aparece com o boneco parado: o da Kaela (NPC) fica invisível até a arte ter a folha de andar.
- **Roupas de NPC aproximadas:** o catálogo não tem túnica, avental, martelo nem roupa de tecido; os NPCs usam o torso de couro, a calça e a capa tingidos (o `modulate` só escurece ou tinge). Peças próprias são trabalho de `área:arte`.
- **Espada sem estocada, tiro e magia; cajado sem golpe e tiro:** a arma sumiria nessas animações, mas o mapeamento de ataque por arma nunca as pede para essas armas (`CharacterLayersTests` confere que a animação de ataque e de skill de cada arma do catálogo tem folha).
- **Dano usa o começo da queda:** a `hurt` do LPC é a queda inteira; a reação ao dano usa só os dois primeiros quadros, que leem como recuo.
- **Ponto de apoio a conferir:** os pés na linha 60 do quadro é uma estimativa; conferir no teste manual e ajustar a constante.
- **Export:** o cliente lê primeiro o PNG cru de `res://assets/provisorio/lpc/`, que só existe no editor. No cliente exportado o Godot leva só a versão importada (sem perda, sem mipmaps), e o `LpcTextures` cai nela (#216). Não é preciso filtro de exportação.
- **Escudo no corpo feminino:** o catálogo só tem a frente do escudo da variante masculina (`shield/crusader/fg/male`); o corpo feminino usa a mesma e pode desencaixar um pouco. A pasta `shield/crusader/fg/female/` está no repositório, com linha no `CREDITS.csv` (OGA-BY 3.0), mas não entrou no catálogo nesta tarefa; pôr a frente do escudo na troca de variante fica para uma tarefa seguinte, se o dono quiser.
- **Cabelo some sob o elmo:** o repositório não tem a variante curta de cabelo do LPC que fica por baixo do elmo; os três elmos escondem o cabelo inteiro. Trocar é mudar o `HidesHair` da peça quando a arte chegar.
- **Peças antigas sem uso:** `body/bodies/*`, `head/heads/*` e `hair/*` continuam no repositório, fora do catálogo; apagar ou não fica com o dono.
