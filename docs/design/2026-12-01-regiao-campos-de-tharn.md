# Valdren — região 1–10: Campos de Tharn (proposta de conteúdo)

Data: 2026-12-01. Status: **decidido em 2026-12-01**: o Lucas aprovou a proposta inteira; as regras de PK do minimapa seguem em aberto. É a primeira parte do passo 5 de `docs/proximos-passos.md` (plano do primeiro entregável). Parte do mundo decidido em `docs/design/2026-12-01-mundo-e-historia.md` (a Coroa Partida, tom sério) e do design da base em `docs/design/2026-11-30-base-do-jogo.md`.

A segunda parte, o plano técnico e as issues, vem depois que este conteúdo for aprovado.

## 1. Estrutura do mapa: zonas interligadas

O Lucas gosta da estrutura de mapa do Albion Online: mapas grandes, que comportam bastante gente, e cada caminho leva a outra parte do mundo. A proposta pega a **mecânica**, não o mapa nem a arte: o mundo é dividido em **zonas**, e cada zona é um mapa grande com saídas nas bordas que levam às zonas vizinhas.

| Item | Proposta |
| --- | --- |
| Região | Conjunto de zonas. Os Campos de Tharn têm 6: a vila e 5 de caça e missão |
| Tamanho de uma zona | 96×96 tiles de 32×32 px (decidido em 2026-12-02; antes 160×160). A pé, atravessar leva cerca de 25 a 30 segundos. As zonas atuais continuam em 160×160 até serem refeitas (#146 a #151) |
| Saídas | Nas bordas, marcadas no chão (estrada, ponte, trilha). Passar por uma leva à zona vizinha, com carregamento curto |
| Caminhos | Mais de um caminho entre zonas sempre que possível, formando voltas, não um corredor único |
| Capacidade | Até 60 jogadores por zona na base. O número final depende da meta de escala (questão 7 de `docs/proximos-passos.md`) |
| Cidade | A vila é uma zona segura: sem combate, com renascimento e NPCs |

**Prós**
- Combina com o que o doc técnico já prevê: cada zona é um mapa no Tiled e uma simulação no servidor, e a área de interesse funciona dentro da zona.
- O servidor pode crescer por zona: zonas cheias podem ganhar mais recursos ou cópias no futuro, sem refazer a base.
- Conteúdo novo entra como zona nova, ligada por uma saída a mais.
- Mapa grande com várias saídas dá sensação de mundo aberto sem exigir um mundo contínuo, que é bem mais difícil de fazer.

**Contras**
- Existe uma tela de carregamento curta ao trocar de zona.
- Grupos podem se separar na troca de zona. Grupos trocando juntos ficam para depois.
- Lutar perto de uma saída tem casos estranhos (fugir pela borda). A regra proposta: quem está em combate não troca de zona por alguns segundos.

## 2. Mapa da região

```
                  [ Bosque de Ysmer ]  (10–20)
                          |
              (5) Orla da Mata  ·  níveis 8–10
                 /                   \
  (3) Colinas do Vigia       (4) Granjas Queimadas
       níveis 5–7     ------       níveis 6–8
                 \                   /
                (2) Vau do Tharn  ·  níveis 3–5
                          |
                (1) Pastos do Moinho  ·  níveis 1–3
                          |
                (0) Vila de Tharn  ·  zona segura
```

| # | Zona | Níveis | Como é | O que tem |
| --- | --- | --- | --- | --- |
| 0 | **Vila de Tharn** | — | Vila de madeira cercada por paliçada, na beira do rio | Renascimento, NPCs, quadro de avisos |
| 1 | **Pastos do Moinho** | 1–3 | Campos abertos, moinho abandonado, cercas caídas | Bichos do campo, primeiros saqueadores |
| 2 | **Vau do Tharn** | 3–5 | Rio largo, uma ponte quebrada e um vau raso | Acampamento dos saqueadores, chefe da primeira parte |
| 3 | **Colinas do Vigia** | 5–7 | Colinas pedregosas, ruína de uma torre de vigia do antigo reino | Lobos, rastros do culto |
| 4 | **Granjas Queimadas** | 6–8 | Fazendas queimadas na Noite das Cinzas, nunca reocupadas | Mortos inquietos, saqueadores |
| 5 | **Orla da Mata** | 8–10 | Começo do Bosque de Ysmer, mata fechando, um santuário escondido | Culto, chefe da região, saída para o Bosque de Ysmer |

As Colinas e as Granjas se ligam entre si. Quem estiver no 6 ou 7 escolhe por onde ir, e a volta para a vila tem dois caminhos.

## 3. Vila de Tharn

O primeiro posto dos Desbravadores no norte. Pequena, mal protegida, com mais gente chegando do que a vila comporta.

| NPC | Papel |
| --- | --- |
| **Capitã Mareth Ivenn** | Comanda o posto pela Regência. Dá a maior parte das missões da cadeia principal |
| **Irmão Doran** | Curandeiro do templo. Ponto de renascimento, cura e poções. Dá duas etapas da cadeia (a erva e os juncos) |
| **Olna, a ferreira** | Entrega os sets de recompensa e conserta equipamento, se houver desgaste. Dá duas etapas da cadeia (o ferro e a pedra que anda) |
| **Velho Tobias** | O mais velho dos nascidos em Tharn. Nasceu depois da Noite das Cinzas e guarda as histórias que a família contava da queda (decidido em 2026-12-02, #133). Conta a história da Noite das Cinzas e dá duas etapas da cadeia (a insígnia e a casa da granja) |
| **Quadro de avisos** | Desativado na #222: fica no mapa, sem missões, e manda o jogador à Capitã (decidido por delegação, 2026-12-03, a revisar) |
| **Mestres de classe** (quatro) | Ensinam as skills dos níveis 1, 5 e 10 do DK, Arqueiro, Mago e Healer |

## 4. Fio da história, níveis 1 a 10

Em três atos, numa cadeia única: cada missão leva à seguinte. O jogo tem só a linha principal (decidido pelo Lucas em 2026-12-03, #222); as secundárias e repetíveis que serviam à história viraram etapas da cadeia, e as outras saíram (decidido por delegação, 2026-12-03, #222, a revisar). A ordem está em `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md`.

**Ato 1, "Chegada" (níveis 1–4).** O jogador chega com uma leva de Desbravadores. A vila precisa de comida e de madeira, e os saqueadores roubam as carroças de suprimento no caminho. O jogador limpa os Pastos do Moinho, recupera uma carroça e descobre que os saqueadores não são bandidos comuns: eles levam ferro e pedra trabalhada das ruínas, não comida.

**Ato 2, "O Vau" (níveis 4–7).** A Capitã manda atacar o acampamento no Vau do Tharn. O chefe dos saqueadores, **Brask, o Meio-Nome**, cai, e com ele aparece uma carta: alguém paga pelas pedras com marcas do antigo reino. O Velho Tobias reconhece as marcas: são da torre de vigia nas colinas, onde os guardas do rei acenderam o alarme na Noite das Cinzas.

**Ato 3, "O Sinal nas Colinas" (níveis 7–10).** Na torre, o jogador acha sinais de um culto que procura algo nas ruínas. Nas Granjas Queimadas, os mortos não descansam: são os primeiros mortos do antigo reino que se levantam, e ninguém sabe por quê. O rastro leva à Orla da Mata, onde o culto guarda um santuário. O chefe da região, **o Arauto Cinzento**, morto-vivo e sacerdote do culto, protege um pedaço de metal escuro com a marca da coroa. É o primeiro fragmento visto no jogo. A missão termina com a Capitã mandando o jogador ao Posto Ardun, no Bosque de Ysmer, e abre a região seguinte.

O que fica plantado para depois: os fragmentos da coroa, o culto, os mortos que se levantam e a pergunta de quem paga pelas pedras.

## 5. Missões

Quantidade para a região, revista na #222 (decidido por delegação, 2026-12-03, a revisar). Antes eram 12 principais, 12 secundárias e 5 repetíveis do quadro.

| Tipo | Quantidade | Observação |
| --- | --- | --- |
| Cadeia principal | 19 | Em ordem, contam a história: 5 no ato 1, 6 no ato 2 e 8 no ato 3. As 12 principais de antes e 7 secundárias e repetíveis incorporadas como etapas. Só as recompensas das missões levam do nível 1 ao 10 |
| Secundárias | 0 | As que não serviam à história saíram dos dados |
| Repetíveis do quadro | 0 | O quadro fica no mapa, desativado |

O motor continua aceitando as três categorias (`principal`, `secundaria`, `repetivel`); só o conteúdo atual é todo `principal`. A cadeia chega até onde o conteúdo vai, o nível 10. Do 10 ao 20 ela continua quando o Bosque de Ysmer existir, e até lá o jogador sobe por caça; do 20 ao 30 a subida é por grind em pontos de caça (#232).

Tipos de missão que a base precisa suportar (o plano técnico parte daqui):

1. **Falar com** um NPC.
2. **Derrotar** N monstros de um tipo.
3. **Coletar** N itens que caem de monstros ou ficam no chão.
4. **Ir até** um lugar.
5. **Derrotar um chefe.**
6. **Escoltar** ou **proteger**: fica de fora da base, por ser mais caro de fazer.

**Recompensas de equipamento** (seguindo "set a cada 5 níveis, arma a cada 10"):

| Nível | Recompensa | Como vem |
| --- | --- | --- |
| 1 | Set e arma iniciais | Já equipados ao criar o personagem |
| 5 | Set do nível 5 | Missão principal do fim do ato 1 |
| 10 | Set e arma do nível 10 | Missão principal final, depois do Arauto Cinzento |

## 6. Monstros

| Monstro | Zonas | Níveis | Comportamento |
| --- | --- | --- | --- |
| Coelho-de-chifre | Pastos | 1–2 | Passivo, foge |
| Javali do campo | Pastos, Vau | 2–4 | Ataca se for atacado |
| Saqueador | Pastos, Vau, Granjas | 2–7 | Agressivo, anda em grupo de 2 ou 3 |
| Saqueador arqueiro | Vau, Granjas | 4–7 | Ataca de longe |
| Lobo das colinas | Colinas | 5–7 | Agressivo, em bando |
| Morto das Granjas | Granjas | 6–8 | Agressivo, lento, resistente |
| Acólito do culto | Colinas, Orla | 7–10 | Mágico, enfraquece o alvo |
| Guardião de pedra | Orla | 8–10 | Lento e forte; guarda o santuário |

**Chefes:**

| Chefe | Onde | Nível | Para quem |
| --- | --- | --- | --- |
| Brask, o Meio-Nome | Vau do Tharn | 5 | Feito para 1 jogador; mais fácil em grupo |
| O Arauto Cinzento | Santuário na Orla da Mata | 10 | Feito para grupo de 2 a 4. Na base, aparece de novo a cada poucos minutos, no mundo aberto |

## 7. Minimapa (requisito para o futuro)

O Lucas quer, no futuro, que o minimapa mostre **quem está na zona** e **quem está marcado como PK** (quem matou outros jogadores).

- **Na base:** o minimapa mostra o terreno da zona, as saídas, os NPCs, o próprio jogador e os membros do grupo.
- **Depois do 30, com o PvP:** mostrar os outros jogadores da zona e destacar os PK. Para isso, o servidor envia a cada jogador uma lista leve da zona inteira (posição aproximada e marca de PK), em ritmo baixo e separada da área de interesse, que continua cuidando do que está perto.
- **Ainda em aberto:** o que torna alguém PK, por quanto tempo dura, e se os outros jogadores aparecem para todos ou só a certa distância. Fica para o design do PvP.

## Decisões

| Item | Situação |
| --- | --- |
| Estrutura de zonas interligadas | **Decidido (2026-12-01)** |
| Tamanho da zona (96×96 tiles de 32 px) e capacidade (60) | **Decidido** (capacidade em 2026-12-01; tamanho revisto de 160×160 para 96×96 em 2026-12-02, #137) |
| Mapas feitos no modo misto: o gerador faz a base de cada zona uma vez e o ajuste fino é à mão no Tiled; o gerador nunca sobrescreve zona ajustada | **Decidido (2026-12-02, #137)** |
| Idade do Velho Tobias: nasceu depois da queda, que foi há duzentos anos | **Decidido (2026-12-02, #133)** |
| As 6 zonas, os nomes e as faixas de nível | **Decidido (2026-12-01)** |
| NPCs e nomes | **Decidido (2026-12-01)** |
| Fio da história nos três atos | **Decidido (2026-12-01)** |
| Quantidade e tipos de missão | **Decidido (2026-12-01)**; quantidade revista na #222 (linha abaixo) |
| Só a linha de missão principal: cada missão leva à seguinte | **Decidido pelo Lucas (2026-12-03, #222)** |
| Cadeia única de 19 missões até o nível 10, com 7 secundárias e repetíveis incorporadas e 10 removidas; quadro de avisos desativado; do 10 ao 20 com o Bosque de Ysmer e do 20 ao 30 por grind | Decidido por delegação (2026-12-03, #222), a revisar |
| Monstros e chefes | **Decidido (2026-12-01)** |
| Minimapa com jogadores e PK | Desejo registrado para depois do 30; regras de PK em aberto |
