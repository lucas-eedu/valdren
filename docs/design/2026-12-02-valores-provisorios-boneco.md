# Valores provisórios do boneco em camadas

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas.** Valores da tarefa 5.3 (#62): peças LPC e cores de cada item, corpo padrão, tempos das animações, ponto de apoio e animação de ataque por arma. Nenhum é número de balanceamento. As peças e as cores ficam em `data/items.json` (campo `visual`; o arquivo já é `"provisorio": true`); os tempos, o ponto de apoio e as peças base ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Appearance/` e no cliente.

Como funciona, no código, e o formato que a arte final precisa seguir: `docs/tecnico/boneco-em-camadas.md`. Licença de cada peça: `docs/arte/licencas.md`.

## Peças e cores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Corpo, cabeça e cabelo padrão (desde a #158) | `aparencia/corpo/male/light`, `aparencia/cabeca/male/light`, `aparencia/cabelo/plain/chestnut`, usados sem dados ou quando a pasta da aparência não tem peça | `LpcPieces.DefaultBody`, `DefaultHead`, `DefaultHair` | É a aparência de `CharacterLookDefaults.Look` (`masculino`, `pele-clara`, `penteado-liso`, `cabelo-castanho`), que repete o boneco de antes. Até a #158 eram `body/bodies/male`, `head/heads/human/male` e `hair/plain/adult`, que saíram do catálogo (os arquivos ficam; apagar é do dono). **Proposta provisória, a revisar pelo Lucas** |
| Variantes do corpo feminino (#158) | torso `male`→`female` (`torso/armour/leather`, `torso/chainmail`, `torso/armour/plate`); perna, bota, luva e braço `male`→`thin` (`legs/pantaloons`, `legs/armour/plate`, `feet/boots/basic`, `feet/armour/plate`, `arms/hands/gloves`, `arms/armour/plate`); elmo `hat/helmet/greathelm/male`→`female`. O elmo de ferro, a capa e as armas servem como estão | `LpcPieces.VariantFor` | São as variantes LPC do corpo feminino já no repositório, com crédito. `data/items.json` continua com a variante `male`; a troca é na montagem. **Proposta provisória, a revisar pelo Lucas** |
| Elmo e cabelo (#158) | os três elmos (`hat/helmet/kettle/adult`, `hat/helmet/greathelm/male` e `female`) escondem o cabelo | `LpcPiece.HidesHair` | A #158 aceita esconder o cabelo ou usar a variante curta; o repositório não tem a variante curta, e trazê-la é trabalho de arte. Trocar é mudar o `HidesHair` da peça. **Proposta provisória, a revisar pelo Lucas** |
| Espada de Desbravador | `weapon/sword/arming`, sem cor | `data/items.json` | Espada de uma mão, a única espada com animação de parado e de golpe |
| Escudo de Tábuas | `shield/crusader`, `#a07848` | `data/items.json` | Único escudo trazido; o marrom aproxima de tábuas |
| Arco de Freixo | `weapon/ranged/bow/normal` (com a flecha `weapon/ranged/bow/arrow` no tiro), sem cor | `data/items.json` e `LpcPieces` | Único arco; sem andar no material de licença aceita, some ao andar |
| Cajado de Aprendiz | `weapon/magic/simple`, sem cor | `data/items.json` | Único cajado com magia (`spellcast`) |
| Cetro do Templo | `weapon/magic/simple`, `#e0c070` | `data/items.json` | Mesmo desenho do cajado, diferenciado pela cor dourada |
| Gibão de Tharn | `torso/armour/leather/male`, sem cor | `data/items.json` | Couro combina com o "gibão" do set inicial da 5.2 (desde a 8.6 fora do equipamento inicial) |
| Calças de Lavrador | `legs/pantaloons/male`, `#8a7a5a` | `data/items.json` | Calça simples de camponês, cor de linho cru |
| Botas de Couro Cru | `feet/boots/basic/male`, sem cor | `data/items.json` | Bota simples |
| Capa de Viagem | `cape/solid` (partes de trás e da frente), `#5a6a48` | `data/items.json` | Capa lisa; verde-musgo de viajante |
| Peças sem item ainda | nenhuma (desde a 8.6 o elmo `hat/helmet/kettle/adult` e a luva `arms/hands/gloves/male` são usados pelos sets) | `LpcPieces` | Antes da 8.6 deixavam os 8 espaços com peça no catálogo |
| Frente do escudo | variante `fg/male` | `LpcPieces` | Combina com o corpo masculino padrão. Escolhido na implementação |
| Escudo no corpo feminino (#158) | usa a mesma frente `fg/male` | `LpcPieces` | Pode desencaixar um pouco; limitação conhecida. A pasta `shield/crusader/fg/female/` está no repositório com crédito, mas não entrou no catálogo nesta tarefa. **Proposta provisória, a revisar pelo Lucas** |

## Sets e armas dos Campos de Tharn (8.6)

Valores da tarefa 8.6 (#83), também **provisórios, a revisar pelo Lucas**. Bônus e nomes em `docs/design/2026-12-02-valores-provisorios-equipamento.md`. Uma cor de modulação por set, a mesma nas 6 peças, para o set ler como conjunto; o material sobe com o nível onde o catálogo tem peça (couro, cota de malha, placas).

Peças novas no catálogo `LpcPieces` (roupas, `<peça>/<animação>.png`): `torso/chainmail/male` e `torso/armour/plate/male` (torso), `legs/armour/plate/male` (perna), `feet/armour/plate/male` (bota), `arms/armour/plate/male` (luva) e `hat/helmet/greathelm/male` (elmo).

| Set | Elmo | Torso | Perna | Luva | Bota | Capa | Cor |
| --- | --- | --- | --- | --- | --- | --- | --- |
| DK 1 (Recruta) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#a08868` |
| DK 5 (Paliçada) | kettle | chainmail | pantaloons | gloves | boots basic | cape/solid | `#9098a0` |
| DK 10 (Vigília) | greathelm | plate | plate | arms plate | feet plate | cape/solid | `#c8ccd4` |
| Arqueiro 1 (Batedor) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#8a9a6a` |
| Arqueiro 5 (Rastreador) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#6a8a4a` |
| Arqueiro 10 (Orla) | kettle | chainmail | pantaloons | gloves | boots basic | cape/solid | `#4a6a3a` |
| Mago 1 (Aprendiz) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#8a8ab0` |
| Mago 5 (Erudito) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#6a6ac0` |
| Mago 10 (Brasa) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#a04a3a` |
| Healer 1 (Noviço) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#d8d0b8` |
| Healer 5 (Peregrino) | kettle | leather | pantaloons | gloves | boots basic | cape/solid | `#e8e0c0` |
| Healer 10 (Relicário) | kettle | chainmail | pantaloons | gloves | boots basic | cape/solid | `#f0e0a0` |

| Arma ou escudo do nível 10 | Peça | Cor |
| --- | --- | --- |
| Espada da Vigília | `weapon/sword/arming` | `#d0d8e8` |
| Escudo da Vigília | `shield/crusader` | sem cor |
| Arco da Orla | `weapon/ranged/bow/normal` | `#806040` |
| Cajado da Brasa | `weapon/magic/simple` | `#c05030` |
| Cetro do Relicário | `weapon/magic/simple` | `#d8e8f0` |
| Escudo do Relicário | `shield/crusader` | `#f0e0a0` |

Motivos e limitações da arte provisória:

- **Cetro continua com o cajado `simple`, não com a maça.** A maça não tem `spellcast` no material trazido, e a animação de skill da maça é golpe (`AttackAnimations`); as skills do Healer são de cura e buff e leem melhor com a magia do cajado, como o `cetro-do-templo` já faz desde a 5.3. A diferença fica na cor.
- **Cajado do nível 10 também é o `simple`, não o `gnarled`.** O `gnarled` trazido não tem `spellcast`, e a arma sumiria durante as skills do Mago.
- **Mago e Healer usam o elmo `kettle` tingido** como "capuz", porque não há capuz nem chapéu de mago com licença aceita (o `celestial` ficou de fora por licença, `docs/arte/licencas.md`). O nome fala de capuz; a arte final resolve.
- **Mago sem cota nem placas** (couro tingido nos três níveis), para não vestir armadura pesada num mago.
- As 6 peças novas têm as dimensões padrão do LPC e as 6 animações do boneco (conferido por `LpcPiecesTests`); nenhuma troca foi necessária.

## Animações

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Parado | quadro 0 da `walk` | `CharacterAnimator.FrameFor` | Nem toda arma tem `idle`; o quadro 0 da `walk` existe em todas as peças que andam e mantém as camadas alinhadas |
| Andar | quadros 1 a 8 da `walk`, 100 ms por quadro, em laço enquanto houver passo | `CharacterAnimations.WalkFrameMs` | Ritmo comum do LPC, legível com o passo por tile |
| Folga do andar entre passos | 60 ms | `EntityAvatar.WalkGraceSeconds` | Escolhido na implementação: o passo seguinte emenda sem piscar o quadro parado |
| Ataques e skill | 70 ms por quadro, uma vez (golpe ≈ 0,42 s, estocada ≈ 0,56 s, tiro ≈ 0,91 s, magia ≈ 0,49 s) | `CharacterAnimations.AttackFrameMs` | Termina antes do próximo ataque básico (intervalo ≥ 1 s) |
| Reação ao dano | quadros 0 e 1 da `hurt`, 100 ms cada, e volta | `CharacterAnimations.HurtFrameMs`, `HurtReactionFrames` | A `hurt` do LPC é a queda inteira; o começo dela lê como recuo |
| Piscar do boneco ao levar dano | clarear (modulação 1,8) por 0,15 s | `LayeredCharacter.FlashModulate`, `FlashSeconds` | Mesma duração do piscar do círculo; o branco puro não se aplica a sprites |
| Morte do jogador | `hurt` inteira, 100 ms por quadro, para no último quadro; mantém a opacidade de 40 % | `CharacterAnimation.Die`, `EntityAvatar.DeadOpacity` | Reaproveita a queda do LPC |
| Animação de ataque por arma | espada e maça golpe; lança estocada; arco tiro; cajado estocada no básico e magia na skill; sem arma golpe no básico e magia na skill | `AttackAnimations` | Segue a issue; depende só da arma porque o cliente não sabe a classe dos outros |

## Posição e ordem

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Ponto de apoio | pés na linha 60 do quadro de 64, coluna 32, no centro do tile | `CharacterAnimator.FootAnchorX`, `FootAnchorY` | Os pés do corpo LPC ficam perto da base do quadro; conferir no teste manual e ajustar a constante se precisar |
| Alto da cabeça | 46 px acima dos pés | `CharacterAnimator.HeadTopAboveFeet` | Escolhido na implementação: a cabeça LPC começa perto da linha 14; o nome e os números de dano ficam acima dela |
| Ordem das camadas | capa (trás) < arma (trás) < escudo (trás) < corpo < perna < bota < torso < luva < cabeça < cabelo < elmo < capa (frente) < escudo (frente) < arma (frente), igual nas 4 direções | `LayerOrder` | As folhas de trás e da frente do LPC já separam o que fica atrás ou na frente em cada direção; botas por cima da calça |
| Licença escolhida por peça | a primeira aceita na ordem da regra de `docs/arte/licencas.md` (CC0, OGA-BY, CC-BY 4.0) | `docs/arte/licencas.md` | A regra manda usar a mais permissiva da lista |
