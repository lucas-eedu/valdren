# Valores provisórios do combate à distância

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas**. Issue #229.

O que é **decidido** (pelo Lucas, em 2026-12-03, no corpo da issue #229): todos os personagens batem de longe. A classe física (na base, só o DK era corpo a corpo, com alcance 1) passa a lançar o golpe até o alvo, sem encostar. O tipo de dano continua físico ou mágico; muda o alcance e a forma de entrega.

O que segue é **decidido por delegação, a revisar** (comentário "Missão: decisão" da issue): os alcances, o balanceamento e o efeito visual desenhado em código por tipo. Os números de jogo estão em `data/classes.json` e `data/skills.json` (`"provisorio": true`); as regras do efeito, como constantes marcadas PROVISÓRIO em `src/Valdren.Shared/Combat/ProjectileRules.cs` e `ProjectileSelector.cs`. Regras técnicas em `docs/tecnico/combate.md` (seção "Efeito do golpe no cliente") e `docs/tecnico/interface-de-combate.md`.

## Alcances e textos

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Alcance do ataque básico do DK | 3 tiles (era 1); sem ganho por nível | É o mais curto das quatro classes (Healer 4, Mago 5, Arqueiro 6). O DK continua sendo o da linha de frente, mais perto do monstro, mas não precisa encostar. |
| Alcance de `talho-firme` e `pancada-de-escudo` | 3 tiles (era 1) | Igual ao ataque básico, como já era a regra das skills (alcance da skill = alcance do básico da classe). |
| Alcances de Arqueiro, Mago e Healer | sem mudança (6, 5 e 4, básico e skills) | Já atacavam à distância. |
| Papel do DK em `classes.json` | "Tanque e dano físico" | Tira o "corpo a corpo", que contradiz a decisão. Continua tanque. |
| Descrição de `talho-firme` | "Um corte de espada tão firme que o fio corre pelo ar até o inimigo." | Mesmo nome; o golpe viaja (onda de corte). |
| Descrição de `pancada-de-escudo` | "Bate o escudo e lança uma onda de impacto que fere o inimigo e o deixa mais lento." | Mesmo nome e efeito; a forma de entrega viaja. |
| Balanceamento dos monstros | sem mudança | Os agressivos e defensivos já perseguem quem bate e fecham 2 tiles em dois passos. O ganho do DK fica em um ou dois golpes de graça por luta, e ele continua com mais vida e defesa. |

O servidor não ganhou regra nova: a mesma validação de alcance (Chebyshev) e de linha de visão vale para todas as classes. Um teste de conteúdo garante alcance de pelo menos 2 tiles em toda classe e em toda skill de classe com dano.

## Efeito do golpe no cliente

Desenhado em código, sem imagem; a arte final fica para uma issue de arte. Não muda o protocolo.

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Tipo no ataque básico, pela arma | espada: corte; lança e arco: perfuração; maça: impacto; cajado ou cetro: magia; sem arma: impacto | O cliente não sabe a classe dos outros jogadores, só a arma, como nas animações de ataque. Na base: DK corte, Arqueiro perfuração, Mago e Healer magia. |
| Tipo em skill | primeiro efeito de dano mágico, ou sem efeito de dano (só debuff): magia; dano físico: o tipo da arma do lançador, com cajado virando impacto; lançador sem arma (monstro): impacto | Mantém o golpe da skill coerente com a arma e o tipo de dano. |
| Quando há projétil | todo dano de jogador em outro alvo, mesmo encostado; dano de monstro só a 2 tiles ou mais (perto, fica o avanço do círculo) | Todas as classes "lançam" o golpe; o monstro corpo a corpo não ganha efeito sem sentido. |
| Janela para associar o dano à skill | 250 ms desde o `SkillUsed` do mesmo lançador | O servidor manda o `SkillUsed` antes dos efeitos, no mesmo passo; 250 ms cobre um passo de folga. |
| Velocidade | 600 px/s, com duração entre 60 e 350 ms | Chega antes do próximo ataque (o menor intervalo é 1200 ms) e se lê até no alcance 6 (192 px, cerca de 320 ms). |
| Corte | arco de 90°, raio 10 px, aço claro `#e8eef8` | Lembra o fio da espada. |
| Perfuração | traço de 12 px com ponta, palha `#f0d890` | Lembra a flecha. |
| Impacto | anel de raio 6 px, laranja `#e09050` | Onda de choque. |
| Magia | orbe de raio 4 px com halo, azul `#8fb8ff` | Projétil arcano. |
| Camada | camada dos bonecos, acima deles e abaixo do número de dano; legível na zona escura como o número | Não esconde o boneco nem o número. |
| Tempo do número de dano | sem mudança (aparece na hora) | Não atrasa a informação do servidor; o projétil é só visual. |

## Para revisar

- Os alcances, em especial o do DK (3): com ele, o DK leva menos dano no começo de cada luta. Se o tanque ficar fácil demais, dá para baixar para 2 ou mexer na vida e na defesa dele, só editando `data/`.
- Formas, cores e velocidade do golpe, até a arte de projétil.
- Se SK e Assassino, quando entrarem, seguem a mesma regra (a decisão diz que sim) e com que alcance.
