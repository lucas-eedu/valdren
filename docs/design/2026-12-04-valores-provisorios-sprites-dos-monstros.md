# Valores provisórios dos sprites dos monstros

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas**. Issue #271.

O que é **decidido** (pelo Lucas, em 2026-12-04, no comentário "Missão: decisão" da #271): o `lobo-das-colinas` usa a folha **cinza** do "[LPC] Wolf Animation", e o uso em CC-BY-SA 3.0 da cabeça de zumbi e do javali está aceito.

O que segue foi **decidido por delegação em 2026-12-04, a revisar pelo Lucas**. Os dados ficam no campo `appearance` de `data/monsters.json` (`"provisorio": true`); o recorte das criaturas, em `src/Valdren.Shared/Appearance/CreatureSheets.cs`; as regras, em `MonsterVisuals.cs`. Formato em `docs/tecnico/formato-de-dados.md`; desenho em `docs/tecnico/boneco-em-camadas.md` (seção "Monstros"); arte e licenças em `docs/arte/2026-12-04-sprites-dos-monstros.md`.

## Aparência de cada monstro

| Monstro | Aparência | Ataque | Motivo |
| --- | --- | --- | --- |
| `coelho-de-chifre` | criatura `coelho` | pulo da folha | Receita da #226. A folha não tem mordida, então o pulo faz as vezes do ataque. Sem animação de morte |
| `javali-do-campo` | criatura `javali` | `boar-attack` | Receita |
| `lobo-das-colinas` | criatura `lobo-1` (`wolfsheet1.png`), `grayscale: true` | morder | Decisão do Lucas (cinza). Nenhuma das 6 folhas é cinza; a 1 é a mais escura e menos saturada, e a dessaturação em código a deixa cinza sem tocar a arte. A forma de chegar ao cinza foi decidida por delegação, a revisar |
| `guardiao-de-pedra` | criatura `golem` | `golem-atk` | Receita, ancorado pela base |
| `saqueador` | corpo e cabeça `aparencia/.../male/light`; botas, calça, camisa `#6a5a3a`, gibão de couro, bandana `#8a2a2a`, adaga | `slash` | Receita. O `body/bodies/male` virou `aparencia/corpo/male/<pele>` na #164 |
| `saqueador-arqueiro` | igual ao saqueador, pele `olive`, arco `weapon/ranged/bow/normal` | `shoot` | Receita. A pele diferente ajuda a distinguir dos saqueadores |
| `brask-o-meio-nome` | pele `taupe`; botas, calça, gibão, elmo grande, maça | `slash` | Receita |
| `acolito-do-culto` | pele `light`; botas, calça, camisa `#2a2a30`, capuz `#4a2a5a` | `spellcast` | Receita. Sem arma, ataca com magia |
| `arauto-cinzento` | pele `light`; botas, calça `#2a2a30`, camisa `#2a2a30`, capuz `#8a8a8a`, cajado `weapon/magic/simple` com `#8a8a8a` | `thrust` | A receita pedia o `gnarled`, mas ele não tem `spellcast` e quebraria a regra das armas do catálogo. O cajado `simple` já está no catálogo, e o `thrust` é a pose de cajado do jogador no ataque básico |
| `morto-das-granjas` | corpo e cabeça de zumbi; calça, camisa `#a08a60` | `slash` | Receita |
| `cavador-morto` | zumbi; botas, calça, bandana `#8a2a2a` | `slash` | Receita |
| `capataz-morto` | corpo e cabeça de esqueleto; gibão de couro, elmo `kettle` | `slash` | Receita |
| `cavaleiro-morto` | esqueleto; botas, grevas, couraça e manoplas de placa, elmo grande, espada `arming` | `slash` | Receita (o catálogo só tem uma cor da espada) |
| `besteiro-morto` | esqueleto; cota de malha, besta | `thrust` | Receita: a besta dispara com a pose `thrust` |

## Outros valores

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Golpe do monstro a distância (#229) | Ataque básico mágico dá magia; `shoot` e `thrust` dão perfuração; o resto (inclusive criatura e círculo) dá impacto | O golpe acompanha a animação, como a issue pede. O corpo a corpo não muda, porque não tem projétil perto. Hoje: o saqueador arqueiro e o besteiro lançam perfuração, o acólito e o arauto lançam magia |
| Tipos de arma das peças novas | Adaga é espada, maça é maça, besta é lança | A animação de ataque e de skill de cada tipo existe nas folhas da peça |
| Folha `thrust` da maça | Fora do catálogo | Não tem linha no `CREDITS.csv` do LPC, e a maça só golpeia |
| Skill de monstro | Toca a mesma animação do ataque básico da aparência (a criatura, o ataque da folha) | Os chefes não têm pose própria de skill na receita. O golpe da skill não muda: a arma desenhada não conta para ele |
| Ferido e morte | O boneco toca `Hurt` e, com vida 0, a morte. A criatura só pisca e, com vida 0, toca a morte quando a folha tem (o coelho não tem). O esmaecer de 0,5 s continua | Mesmo comportamento do jogador, sem animação nova |
| Dessaturação | Luminância com pesos 0,299; 0,587; 0,114, aplicada antes do `modulate` | Pesos usuais de luminância; o `modulate` continua tingindo por cima |
| Tempos das criaturas | Os do boneco: 100 ms por quadro no andar (em laço, todos os quadros), 70 ms no ataque (uma vez) e 100 ms na morte (uma vez) | Mesmo ritmo dos bonecos, sem número novo |
| Pés e topo das criaturas | Pés **por faixa** (`CreatureStrip.FootX` e `FootY`), no centro do quadro, na base do desenho; topo por criatura, perto do alto da cabeça | O lobo tem quadros de 32×64 (frente e costas) e de 64×32 (lado), então um ponto único por criatura não serve (desvio do plano aceito na emenda de 2026-12-04). Medidos nas folhas: coelho pés na linha 49 do quadro de 72, topo 26; javali pés 57 (costas), 58 (frente) e 51 (lado), topo 45; lobo pés 62 (frente), 60 (costas) e 31 (lado, quadro de 64×32), topo 56; golem pés 59 (frente e costas) e 61 (lado) no andar, 90 e 93 no ataque (quadro de 64×96) e 58 na morte, topo 60 |
| Recorte do lobo | Andar, morder e morrer; parado é o quadro 0 do andar. De costas, morder tem um quadro só | É o que a folha tem: a vista de costas da mordida é um quadro |
| Morte do golem | As duas linhas da folha são vistas de frente: a linha 0 vale para baixo, esquerda e direita; a linha 1 (a outra queda), para cima | A folha não tem morte de lado nem de costas |
| Reserva | Monstro sem `appearance`, com corpo ou cabeça inválidos, criatura desconhecida ou sem textura fica com o círculo de cor, que avança ao atacar | O jogo continua jogável se faltar arte |
