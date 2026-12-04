# Visão de grinding (estilo Lineage 2)

**Status:**
- A direção é **decidida pelo Lucas** (2026-12-03, #235).
- Os detalhes marcados **decidido por delegação** foram escolhidos pelo vigia na noite de 2026-12-03 para 2026-12-04. Ficam **a revisar pelo Lucas**.
- Em 2026-12-04 o Lucas **confirmou** cinco deles, marcados abaixo como **confirmado pelo Lucas**: PvP a partir do 20, queda de item com karma, ouro como item, bônus de grupo e macro só no cliente. Os números continuam provisórios até o rebalanceamento (#267).
- O que está marcado **proposta** ainda não foi decidido.

## A direção

Decidido pelo Lucas, 2026-12-03:

- Valdren é um MMO de **grinding** no estilo do Lineage 2.
- A **cadeia principal de missões** guia o jogador no começo (#222). Depois dela, o jogo vira **grind**: subir de nível e fazer equipamento caçando em pontos com muitos monstros.
- O **macro de caça** é recurso oficial do jogo, não um bot proibido. O jogador marca na barra o que usar e liga o macro, que caça e recolhe o loot sozinho.
- A economia gira em torno do **mercado entre jogadores**: troca direta e lojas paradas no mapa.
- Há **PvP**.
- **Grupos** caçam em lugares mais difíceis, que dão mais experiência e mais loot.

## Ciclo do jogo por faixa de nível

| Faixa | Como se sobe | O que já existe | Situação |
|---|---|---|---|
| 1–10 | Cadeia principal de missões, cada uma levando à seguinte, em Tharn | 19 missões (#222), caminhada automática (#228), skill inicial (#230) | Decidido pelo Lucas |
| 10–20 | Cadeia principal continua no Bosque de Ysmer. Até ele existir, caça nas zonas de Tharn | Zonas de Tharn | Decidido por delegação (#222), a revisar |
| 20–30 | Grind nos pontos de caça com o macro: solo na Pedreira Velha, em grupo na Guarnição Caída | Pedreira Velha e Guarnição Caída (#239), macro (#232), auto-loot (#231) | Decidido por delegação (#239), a revisar |
| 30–50 | Grind total em pontos cada vez mais difíceis, com PvP, mercado e grupos | Ainda não há conteúdo | Proposta |

## O macro de caça

- O jogador marca na barra de ação, com o clique direito, as skills, os buffs e os consumíveis de uso automático (#233) e liga o macro (#232).
- O macro caça em volta do ponto de partida, num raio de 3 a 15 tiles:
  - escolhe o monstro mais perto, com prioridade para quem atacou o jogador;
  - usa as skills marcadas em rotação;
  - relança os buffs antes de acabarem;
  - toma poções nos limiares escolhidos;
  - recolhe o loot com o auto-loot.
- Roda **no cliente**, com o jogo aberto. O servidor valida cada ação como se fosse do jogador, sem atalho nem bônus.
  - Decidido por delegação (#232) e confirmado pelo Lucas em 2026-12-04.
  - Farm com o jogador desconectado (como as lojas offline do L2) fica como **proposta** para depois.
- Se a economia inflar com bots 24 h, rever as taxas de drop, a fonte de ouro e a curva de experiência quando houver dados dos testes (#267).

## Pontos de caça

- **Solo (top spot):** muitos monstros juntos e reaparecimento rápido, para o macro rodar por horas.
  - Exemplo: Pedreira Velha, 55 monstros, reaparecimento de 12 a 15 s.
- **Grupo:** monstros em bandos e mais fortes, com bônus de zona quando 2 ou mais jogadores dividem o abate:
  - experiência +30 %, somada aos +10 % por membro;
  - chance de loot ×1,5.

  Exemplo: Guarnição Caída. Decidido por delegação (#239) e confirmado pelo Lucas em 2026-12-04 como ponto de partida.
- **Proposta:** cada faixa de 10 níveis depois do 30 ganha um ponto solo e um de grupo, com o loot ligado aos sets da faixa.

## Economia, mercado e troca

- **Ouro:** é um item empilhável do inventário (`ouro`, tipo `moeda`), como a adena do L2. Os monstros dão nível × 3 de ouro, dividido entre quem participou do abate (#237). O formato foi confirmado pelo Lucas em 2026-12-04; o valor continua provisório.
- **Troca direta:** entre dois jogadores próximos, com dupla confirmação e troca atômica no servidor (#236).
- **Lojas de jogador:** venda ou compra, paradas numa zona segura, com título sobre a cabeça e taxa pequena (#237).
- **Proposta:** os sumidouros de ouro (reparo, refino, taxas maiores) entram junto com o crafting e o refino, quando eles saírem do "fora da base".

## PvP

- Combate entre jogadores no estilo do L2, fora das zonas seguras, **a partir do nível 20** (#238):
  - quem bate num jogador fica marcado (nome roxo);
  - matar jogador não marcado e sem karma dá karma (nome vermelho);
  - com karma, os NPCs não atendem e a morte perde o dobro de experiência, com chance de derrubar um item.
- Decidido por delegação e confirmado pelo Lucas em 2026-12-04, inclusive a queda de item com karma. O design da base dizia "PvP depois do 30".
- **Proposta:** guildas e guerra de guildas continuam fora até o grind e o mercado estarem estáveis.

## O que muda no design da base

Mudanças em relação a `docs/design/2026-11-30-base-do-jogo.md`:

- **Fora da base:** "comércio entre jogadores", "PvP" e "grinding" saíram do "fora da base". Troca, lojas, PvP e os pontos de caça 20–30 entraram nesta noite. Continuam fora: crafting, refino e encantamento, guildas, níveis 30–50, as classes SK, Assassino e Mago das sombras, casas e mobile.
- **Missões:** a cadeia principal passa a ser o caminho até o 20, e não mais o jogo inteiro da base (#222).
- **Morte:** "a morte não perde itens" ganhou uma exceção, que é quem tem karma (#238).
- **Anti-objetivo:** o "não começar pelos sistemas avançados (PvP) antes da base estar divertida" ficou para trás nesta noite. O Lucas deve revisar se mantém a ordem ou se o grind é a própria base.

## Cards ligados a esta visão

- #231 auto-loot
- #232 macro de caça
- #233 barra de ação
- #236 troca
- #237 lojas e ouro
- #238 PvP
- #239 pontos de caça 20–30
- #258 pose sentada da loja (arte)
