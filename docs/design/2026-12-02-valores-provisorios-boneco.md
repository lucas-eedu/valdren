# Valores provisórios do boneco em camadas

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas.** Valores da tarefa 5.3 (#62): peças LPC e cores de cada item, corpo padrão, tempos das animações, ponto de apoio e animação de ataque por arma. Nenhum é número de balanceamento. As peças e as cores ficam em `data/items.json` (campo `visual`; o arquivo já é `"provisorio": true`); os tempos, o ponto de apoio e as peças base ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Appearance/` e no cliente.

Como funciona, no código, e o formato que a arte final precisa seguir: `docs/tecnico/boneco-em-camadas.md`. Licença de cada peça: `docs/arte/licencas.md`.

## Peças e cores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Corpo, cabeça e cabelo padrão | `body/bodies/male`, `head/heads/human/male`, `hair/plain/adult` | `LpcPieces.DefaultBody`, `DefaultHead`, `DefaultHair` | Um padrão único; são as variantes com mais peças compatíveis no material trazido (as roupas têm variante `male`). A escolha de aparência fica para a criação (decisão pendente, fora do escopo) |
| Espada de Desbravador | `weapon/sword/arming`, sem cor | `data/items.json` | Espada de uma mão, a única espada com animação de parado e de golpe |
| Escudo de Tábuas | `shield/crusader`, `#a07848` | `data/items.json` | Único escudo trazido; o marrom aproxima de tábuas |
| Arco de Freixo | `weapon/ranged/bow/normal` (com a flecha `weapon/ranged/bow/arrow` no tiro), sem cor | `data/items.json` e `LpcPieces` | Único arco; sem andar no material de licença aceita, some ao andar |
| Cajado de Aprendiz | `weapon/magic/simple`, sem cor | `data/items.json` | Único cajado com magia (`spellcast`) |
| Cetro do Templo | `weapon/magic/simple`, `#e0c070` | `data/items.json` | Mesmo desenho do cajado, diferenciado pela cor dourada |
| Gibão de Tharn | `torso/armour/leather/male`, sem cor | `data/items.json` | Couro combina com o "gibão" do set inicial |
| Calças de Lavrador | `legs/pantaloons/male`, `#8a7a5a` | `data/items.json` | Calça simples de camponês, cor de linho cru |
| Botas de Couro Cru | `feet/boots/basic/male`, sem cor | `data/items.json` | Bota simples |
| Capa de Viagem | `cape/solid` (partes de trás e da frente), `#5a6a48` | `data/items.json` | Capa lisa; verde-musgo de viajante |
| Peças sem item ainda | elmo `hat/helmet/kettle/adult`, luva `arms/hands/gloves/male` | `LpcPieces` | Deixam os 8 espaços com peça no catálogo para os sets da 8.6 |
| Frente do escudo | variante `fg/male` | `LpcPieces` | Combina com o corpo masculino padrão. Escolhido na implementação |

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
