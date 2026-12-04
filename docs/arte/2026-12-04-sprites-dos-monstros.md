# Sprites dos monstros (#226)

Atualizado em 2026-12-04. Este documento diz qual arte cada monstro de `data/monsters.json` usa, de onde ela veio e com que licença. **Proposta, decidida por delegação em 2026-12-04, a revisar pelo Lucas.** Desde a #271 os monstros são desenhados com essa arte no cliente (campo `appearance` de `data/monsters.json`); o círculo colorido (`EntityAvatar.MonsterColors`) ficou só como reserva quando falta arte (ver o fim).

**Decidido pelo Lucas em 2026-12-04 (#271):** o `lobo-das-colinas` usa a folha **cinza** do "[LPC] Wolf Animation", e o uso em CC-BY-SA 3.0 da cabeça de zumbi e do javali está aceito.

## Prévia

![Prévia dos monstros humanoides e mortos-vivos](imagens/2026-12-04-previa-monstros.png)

Quadro de frente (animação `walk`, linha "para baixo", primeiro quadro; no `saqueador-arqueiro`, quadro 8 do `shoot`, porque o arco não tem `walk`), ampliado 3×. As cores da prévia são aproximadas com filtro de CSS; no jogo, a cor sai do `modulate` da receita abaixo, como já acontece com os NPCs.

## Peças novas no LPC

Trazidas do [Universal LPC Spritesheet Character Generator](https://github.com/LiberatedPixelCup/Universal-LPC-Spritesheet-Character-Generator), commit `86a3719ee4a7e2e9fb27c7c152e29a741d3e930a` (o mesmo das outras peças), para `client/assets/provisorio/lpc/`, no mesmo caminho do gerador. Só vieram as animações que o jogo usa (`walk`, `slash`, `shoot`, `thrust`, `spellcast`, `hurt`, `idle` e `combat_idle`, as que a peça tiver). As linhas de crédito foram copiadas do `CREDITS.csv` do gerador para `client/assets/provisorio/lpc/CREDITS.csv`.

| Peça (pasta) | Animações | Licenças no `CREDITS.csv` | Licença usada |
| --- | --- | --- | --- |
| `body/bodies/skeleton` | walk, slash, shoot, thrust, spellcast, hurt, idle | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `body/bodies/zombie` (`<animação>/zombie.png`) | walk, slash, shoot, thrust, spellcast, hurt | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `head/heads/skeleton/adult` | as 8 | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `head/heads/zombie/adult` | as 8 | **CC-BY-SA 3.0, GPL 3.0** | CC-BY-SA 3.0 (ver "Cuidado") |
| `hat/cloth/hood/adult` | as 8 | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `hat/cloth/bandana/adult` | as 8 | OGA-BY 3.0, CC-BY-SA 3.0 | OGA-BY 3.0 |
| `torso/clothes/longsleeve/longsleeve/male` | as 8 | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `weapon/sword/dagger` (frente e `behind/`) | walk, slash, thrust, hurt | OGA-BY 3.0, CC-BY-SA 3.0, GPL 3.0 | OGA-BY 3.0 |
| `weapon/ranged/crossbow` (`background/`, `foreground/` e as folhas juntas) | walk, thrust, hurt | CC0 | CC0 |

Calça simples não precisou: as `legs/pantaloons/male` que já estavam no repositório servem.

O esqueleto e o zumbi não têm `combat_idle` (o corpo do zumbi também não tem `idle`). Na falta, o cliente pode usar o primeiro quadro do `walk`.

**Besta.** No gerador, a besta dispara com a pose `thrust` do corpo (não tem `shoot`): a folha `weapon/ranged/crossbow/*/thrust/crossbow.png` é a besta apontada e disparando. O `besteiro-morto` usa a besta, não o arco.

**Cuidado.** A cabeça de zumbi (`head/heads/zombie/adult`) só existe em CC-BY-SA 3.0 / GPL 3.0. A direção de arte aceita CC-BY-SA nos bonecos LPC, mas `docs/arte/licencas.md` prefere OGA-BY, CC0 ou CC-BY 4.0 neles. **Decidido pelo Lucas em 2026-12-04 (#271):** o uso em CC-BY-SA 3.0 está aceito, e a cabeça de zumbi entra como está.

**Maça.** No catálogo, a `weapon/blunt/mace` entra com andar, dano e golpe (`attack_slash`, quadro de 192). A folha `thrust/mace.png` fica de fora: não tem linha no `CREDITS.csv` da pasta do LPC, e a maça não usa a estocada.

## Criaturas do OpenGameArt

Baixadas em 2026-12-04 para `client/assets/provisorio/criaturas/`, sem alteração, com crédito em `client/assets/provisorio/criaturas/CREDITS.csv`. Não seguem o formato de camadas do LPC: cada uma é uma folha própria, com quadros e linhas diferentes.

| Monstro | Pasta | Origem | Licenças na página | Licença usada | Animações |
| --- | --- | --- | --- | --- | --- |
| `coelho-de-chifre` | `criaturas/coelho/rabbit.png` | [Reorganised LPC rabbit](https://opengameart.org/content/reorganised-lpc-rabbit) (Evert), do [coelho de Redshrike](https://opengameart.org/content/bunny-rabbit-lpc-style-for-pixelfarm) | OGA-BY 3.0, CC-BY 3.0, CC-BY-SA 3.0 | OGA-BY 3.0 | pulo nas 4 direções; 288×576 |
| `javali-do-campo` | `criaturas/javali/boar-{walk,attack,die,stand}.png` | [LPC Wild Boar](https://opengameart.org/content/lpc-wild-boar) (BenCreating, daneeklu, Sharm) | **CC-BY-SA 3.0, GPL 3.0** | CC-BY-SA 3.0 (ver "Cuidado") | andar, ataque, morte, parado; 4 direções |
| `lobo-das-colinas` | `criaturas/lobo/wolfsheet1.png` a `wolfsheet6.png` (6 cores) | [[LPC] Wolf Animation](https://opengameart.org/content/lpc-wolf-animation) (Redshrike, encomenda de William.Thompsonj) | CC-BY 4.0, CC-BY 3.0, GPL 3.0, GPL 2.0, OGA-BY 3.0 | OGA-BY 3.0 | andar, correr, morder, uivar, morrer; 640×384 |
| `guardiao-de-pedra` | `criaturas/golem/golem-{walk,atk,die}.png` | [[LPC] Golem](https://opengameart.org/content/lpc-golem) (Redshrike, encomenda de William.Thompsonj) | CC-BY 4.0, CC-BY 3.0, GPL 3.0, GPL 2.0, OGA-BY 3.0 | OGA-BY 3.0 | andar, ataque, morte; quadros de 64×64 |

O javali só existe em CC-BY-SA 3.0 / GPL 3.0, igual à cabeça de zumbi; o uso em CC-BY-SA 3.0 foi aceito pelo Lucas em 2026-12-04 (#271). Do pacote do javali vieram só as quatro folhas do bicho, sem as armaduras e o barril; o `Read Me.txt` do pacote está ao lado, como `criaturas/javali/LEIAME-original.txt`, porque ele pede a atribuição naquele texto. O chifre do coelho-de-chifre não existe na arte: o coelho entra como está.

**Cor do lobo.** O Lucas decidiu em 2026-12-04 (#271) que o lobo é cinza. Nenhuma das seis folhas do repositório é cinza: são todas marrons, da mais escura (`wolfsheet1.png`) às avermelhadas (`wolfsheet4.png` e `wolfsheet5.png`). O jogo usa a `wolfsheet1.png`, a mais escura e menos saturada, dessaturada em código (`"grayscale": true` no `appearance` do `lobo-das-colinas`, um shader no cliente que troca a cor pela luminância), sem tocar na imagem. **A forma de chegar ao cinza foi decidida por delegação, a revisar pelo Lucas.**

## Receitas dos humanoides e mortos-vivos

Camadas de baixo para cima. "Atrás" e "frente" são as duas camadas da arma (a de trás vai abaixo do corpo). As cores (`modulate`) são proposta, no mesmo formato do `appearance.pieces` dos NPCs em `data/npcs.json`.

| Monstro | Corpo e cabeça | Roupas (de baixo para cima) | Chapéu ou elmo | Arma |
| --- | --- | --- | --- | --- |
| `saqueador` | `body/bodies/male`, `head/heads/human/male` | `feet/boots/basic/male`, `legs/pantaloons/male`, `torso/clothes/longsleeve/longsleeve/male` (`#6a5a3a`), `torso/armour/leather/male` | `hat/cloth/bandana/adult` (`#8a2a2a`) | `weapon/sword/dagger` (atrás `behind/`, frente) |
| `saqueador-arqueiro` | igual ao saqueador | igual ao saqueador | igual ao saqueador | `weapon/ranged/bow/normal` e a flecha `weapon/ranged/bow/arrow` (o arco só aparece no tiro e no dano) |
| `brask-o-meio-nome` | `body/bodies/male`, `head/heads/human/male` | botas, `legs/pantaloons/male`, `torso/armour/leather/male` | `hat/helmet/greathelm/male` | `weapon/blunt/mace` (atrás `universal_behind/`, frente) |
| `acolito-do-culto` | `body/bodies/male`, `head/heads/human/male` | botas, `legs/pantaloons/male`, `torso/clothes/longsleeve/longsleeve/male` (`#2a2a30`) | `hat/cloth/hood/adult` (`#4a2a5a`) | nenhuma (ataca com magia) |
| `arauto-cinzento` | `body/bodies/male`, `head/heads/human/male` | botas, `legs/pantaloons/male` (`#2a2a30`), `torso/clothes/longsleeve/longsleeve/male` (`#2a2a30`) | `hat/cloth/hood/adult` (`#8a8a8a`) | `weapon/magic/gnarled` (`background`, `foreground`); no jogo, `weapon/magic/simple` (`#8a8a8a`), ver abaixo |
| `morto-das-granjas` | `body/bodies/zombie`, `head/heads/zombie/adult` | `legs/pantaloons/male`, `torso/clothes/longsleeve/longsleeve/male` (`#a08a60`) | nenhum | nenhuma |
| `cavador-morto` | `body/bodies/zombie`, `head/heads/zombie/adult` | botas, `legs/pantaloons/male` | `hat/cloth/bandana/adult` (`#8a2a2a`) | nenhuma |
| `capataz-morto` | `body/bodies/skeleton`, `head/heads/skeleton/adult` | `torso/armour/leather/male` | `hat/helmet/kettle/adult` | nenhuma |
| `cavaleiro-morto` | `body/bodies/skeleton`, `head/heads/skeleton/adult` | `feet/armour/plate/male`, `legs/armour/plate/male`, `torso/armour/plate/male`, `arms/armour/plate/male` | `hat/helmet/greathelm/male` | `weapon/sword/arming` (`bg`, `fg`, cor `steel`) |
| `besteiro-morto` | `body/bodies/skeleton`, `head/heads/skeleton/adult` | `torso/chainmail/male` | nenhum | `weapon/ranged/crossbow` (`background`, `foreground`; dispara com `thrust`) |

As peças `body/bodies/male`, `head/heads/human/male` e as roupas já estavam no repositório (seção "Peças usadas pelo boneco" de `docs/arte/licencas.md`).

**Diferenças no jogo (#271), decididas por delegação, a revisar pelo Lucas:**

- **Corpo humano.** O `body/bodies/male` e o `head/heads/human/male` saíram do catálogo na #164. Os humanoides usam o corpo e a cabeça da aparência, `aparencia/corpo/male/<pele>` e `aparencia/cabeca/male/<pele>`: pele `light` no saqueador, no acólito e no arauto, `olive` no saqueador arqueiro (para distinguir dos saqueadores) e `taupe` no Brask.
- **Cajado do arauto.** O `arauto-cinzento` usa o cajado `weapon/magic/simple` (cor `#8a8a8a`) no lugar do `weapon/magic/gnarled`: o `gnarled` não tem a folha `spellcast`, e a regra do catálogo exige que toda arma tenha a folha da sua animação de skill. O ataque do arauto é o `thrust`, a pose do cajado no ataque básico do jogador.
- **Animação do ataque.** `slash` no saqueador, no Brask e nos mortos-vivos de corpo a corpo; `shoot` no saqueador arqueiro; `spellcast` no acólito; `thrust` no arauto e no besteiro morto.

Os valores estão resumidos em `docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md`.

## Feito na #271

- As peças novas entraram no catálogo `LpcPieces` (caminhos, camadas e tipo de arma: a adaga é espada, a maça é maça e a besta é lança, porque dispara com a pose `thrust`).
- Cada monstro tem o campo `appearance` em `data/monsters.json`, numa de duas formas: em camadas (corpo, cabeça, peças e ataque) ou criatura (folha própria). O formato está em `docs/tecnico/formato-de-dados.md`.
- O cliente desenha o monstro com o boneco em camadas (como os NPCs) ou com a folha da criatura, recortada em quadros pelo catálogo `CreatureSheets` (ver `docs/tecnico/boneco-em-camadas.md`). O círculo continua como reserva quando falta arte.
- A besta usa a animação `thrust` no ataque à distância, não a `shoot`.
