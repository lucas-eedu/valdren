# Valores provisórios do PvP (marcação e karma)

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores, textos e escolhas da issue #238 (PvP com marcação e karma, estilo L2). Não há arquivo de dados para isso: `data/` só tem coleções (monstros, itens, skills), e estas são regras do servidor, como as do grupo, do auto-loot, da troca e da loja. Os números ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Pvp/PvpRules.cs`, os textos em `src/Valdren.Shared/Pvp/PvpTexts.cs` e as cores em `src/Valdren.Shared/Pvp/PvpNameColors.cs`. Como funciona está em `docs/tecnico/pvp.md`.

## O que foi decidido e o que é proposta

- **Decidido por delegação** (2026-12-03, no corpo da issue, **a revisar**): o PvP a partir do nível 20 fora das zonas seguras; a marcação de 30 s (nome roxo); o karma por matar jogador não marcado e sem karma (nome vermelho), com os NPCs sem atender, a morte perdendo mais experiência e com chance de derrubar item, e o karma caindo caçando; a perda normal sem karma; as cores do nome e o aviso de zona segura.
- **Decidido por delegação** (2026-12-04, #238, **a revisar**): as escolhas abaixo.
- **Proposta** (2026-12-04, **a revisar**): a tabela de valores e os textos.

## Escolhas (decididas por delegação, 2026-12-04, #238, a revisar)

- **PvP a partir do 20, não do 30.** A tabela de `docs/proximos-passos.md` e o documento da base diziam "PvP depois do 30"; a issue, por delegação, liberou no 20. Os dois documentos ganharam uma nota.
- **Item que cai na morte.** A base decidiu "a morte não perde itens". A issue abre a exceção só para quem tem karma.
- **Como se bate num jogador não marcado.** De propósito, pelo item "Atacar" do menu do botão direito (`ForceAttack`), no lugar do Ctrl do L2. Ele fica no fim do menu, depois de "Propor troca" e "Ver loja", para um clique de troca ou de loja não virar ataque. Jogador marcado ou com karma é batido só com o `SelectTarget`, como no L2. Escolher qualquer alvo pelo `SelectTarget` tira o forçado.
- **Grupo:** membros do mesmo grupo nunca se batem.
- **Skills:** só as de alvo único `inimigo` atingem jogadores; as de área continuam só em monstros, para não marcar ninguém sem querer. Dano e debuff em jogador contam como golpe e marcam; cura e buff não marcam.
- **Quem revida** também fica marcado (bate em alvo sem karma). Por isso a luta de mão dupla não dá karma a ninguém.
- **O karma não cai ao morrer**, só caçando, como a issue diz. A perda dobrada e a queda de item valem em qualquer morte com karma, não só na morte em PvP.
- **Guardas:** não existem no jogo. "Guardas e NPCs não atendem" vira a recusa de diálogo de todo NPC. Guarda que ataca quem tem karma fica para depois.
- **Troca e loja com karma:** continuam liberadas, porque são entre jogadores, não com NPC. A loja só abre em zona segura, onde não há PvP, então o dono de loja não é atacado; a troca é cancelada pelo combate que o golpe causa.
- **Lista leve da zona** para destacar quem tem karma no minimapa (doc da região, linha "Depois do 30"): fica para depois.
- **Onde ficam as regras:** em código (`PvpRules`), não em `data/`, porque `data/` só tem coleções e criar um formato novo de dados só para isso seria trabalho fora da issue.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Nível mínimo | 20, para quem bate e para quem apanha | Decidido na issue (por delegação). |
| Duração da marcação | 30 s, renovados a cada golpe | Decidido na issue; renovar é o comportamento do L2. |
| Karma por morte | +100 por vítima sem marcação e sem karma | Número redondo; com a queda abaixo, são 20 abates de monstro por morte. |
| Teto do karma | 10.000 | Evita estouro e limita a punição acumulada a 100 mortes. |
| Queda por monstro | −5 por abate que dá experiência ao jogador (inclusive a parte de grupo), até 0 | Limpar uma morte custa uma caçada curta (20 monstros), na linha "o karma cai caçando" da issue. |
| Perda de experiência com karma | o dobro da porcentagem do nível | "Perde mais XP" da issue; dobrar é o mais simples e continua limitado à experiência atual. |
| Chance de queda | 25% por morte com karma, 1 item, a pilha inteira do espaço | Punição sentida sem esvaziar o personagem; a pilha inteira evita dividir a pilha. |
| Itens que nunca caem | tipo `missao` e `moeda` (o `ouro`) | Item de missão travaria a cadeia principal; o ouro vive numa pilha só e cairia inteiro. |
| Item derrubado | no chão, no tile da morte, sem dono, some em 120 s | Mesmo tempo do item no chão do auto-loot (#231). |
| Cores do nome | branco `#FFFFFF`, roxo `#B070FF`, vermelho `#FF4040` | As da issue; tons claros, legíveis sobre o terreno. O próprio nome mantém a cor de sempre sem marcação nem karma. |

## Textos

| Onde | Texto |
| --- | --- |
| Entrar numa zona segura | "Você entrou numa zona segura." |
| Sair da zona segura | "Você saiu da zona segura. Aqui outros jogadores podem atacar." |
| Karma mudou | "Seu karma agora é {n}." |
| Karma zerado | "Seu karma foi limpo." |
| Item derrubado | "Você derrubou {item} x{q} ao morrer." (o `x{q}` só com quantidade maior que 1) |
| Recusa do NPC | "Ninguém aqui fala com quem carrega sangue inocente." |
| Menu do botão direito | "Atacar" |
