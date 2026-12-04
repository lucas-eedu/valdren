# Valdren — design da base do jogo

Data: 2026-11-30. Status: base aprovada em conversa; números de balanceamento ainda em aberto (ver `docs/proximos-passos.md`).

## Intenção

Valdren é um MMORPG original, 2D em pixel art com visão de cima, feito para ser lançado comercialmente. O desenvolvimento é também um hobby: o jogo vai sendo jogado com amigos enquanto amadurece, então ter algo jogável cedo importa mais do que ter tudo pronto.

Referências de sensação e de sistemas: **MU Online, Lineage 2, Perfect World, Karos Online e Ravendawn**. Na prática é o "MMO asiático clássico" (classes bem definidas, sets, refino, PvP) com o visual e o mundo de um Ravendawn. Nada é copiado: nomes, arte, mapas, itens e textos são próprios. Mecânicas e gênero são livres; ativos e marcas dos jogos de referência não entram.

## Escopo do jogo completo e da base

| Faixa | Como evolui | Status |
| --- | --- | --- |
| Nível 1–20 | Uma cadeia única de missões principais, cada uma levando à seguinte (só a linha principal: decidido pelo Lucas em 2026-12-03, #222), com um pouco de experiência de monstros. Hoje a cadeia chega ao 10, nos Campos de Tharn; do 10 ao 20 ela continua quando o Bosque de Ysmer existir, e até lá a subida é por caça (decidido por delegação, 2026-12-03, #222, a revisar) | **Base — primeiro alvo** |
| Nível 20–30 | Grind em pontos de caça (#232) (decidido por delegação, 2026-12-03, #222, a revisar) | **Base — primeiro alvo** |
| Nível 30–50 | Fim das missões, evolução por grinding; PvP liberado no 30 (nota: o PvP com marcação e karma entrou na #238 a partir do nível 20, decidido por delegação, a revisar; ver `docs/tecnico/pvp.md`) | Depois da base |

A base **não tem crafting** nem sistemas diferenciados ainda. Ela existe para provar que o jogo é divertido do nível 1 ao 30.

**Primeiro entregável dentro da base:** só a região dos níveis 1–10, completa e jogável com os amigos. Ela valida movimento, combate, missões, equipamento, skills e o lado multijogador antes de produzir conteúdo das outras regiões.

## Mundo

- Um mapa do mundo (visão geral) e regiões jogáveis em tiles.
- Cada região é um conjunto de zonas interligadas por saídas nas bordas (decidido em 2026-12-01). Detalhes na região 1–10: `docs/design/2026-12-01-regiao-campos-de-tharn.md`.
- Três regiões na base: **níveis 1–10**, **10–20** e **20–30**.
- Cada região tem uma cidade ou ponto seguro (renascimento, NPCs de missão).
- Premissa, continente e tom (decidido em 2026-12-01): "A Coroa Partida", no continente de Valdren, com tom sério. Regiões e cidades: Campos de Tharn (Vila de Tharn, 1–10), Bosque de Ysmer (Posto Ardun, 10–20) e Ruínas de Caldris (Forte Kessra, 20–30). Detalhes em `docs/design/2026-12-01-mundo-e-historia.md`.

## Classes

Planejadas para o jogo:

| Classe | Papel | Referência | Arma |
| --- | --- | --- | --- |
| **DK (Dark Knight)** | Tanque e dano físico (golpes que viajam até o alvo; revisto em 2026-12-03, #229) | Dark Knight do MU | Espada e escudo |
| **Arqueiro** | Dano físico à distância | Clássico | Arco (duas mãos) |
| **Mago** | Dano mágico em área | Clássico | Cajado (duas mãos) |
| **Healer** | Cura e buffs | Clássico | Cetro e escudo |
| **SK** | Híbrido: dano corpo a corpo e mágico com a espada, controle (atordoar, lentidão), segundo tanque (quando entrar, também ataca à distância, #229) | Seeker do Perfect World | Espada longa de duas mãos |
| **Assassino** | Dano físico corpo a corpo, rápido (quando entrar, também ataca à distância, #229) | Clássico | Duas adagas (a segunda na mão secundária) |
| **Mago das sombras** | Dano mágico com maldições e efeitos negativos | Dark elf do Lineage 2 | Cajado ou livro sombrio |

**Na base (proposta aceita):** DK, Arqueiro, Mago e Healer — fecham um grupo completo. SK, Assassino e Mago das sombras entram depois.

Os nomes das classes no jogo podem mudar; "DK" e "SK" são nomes de trabalho.

## Aparência do personagem

**Decidido em 2026-12-02 (#135):** na criação, o jogador escolhe nome, classe, **gênero**, **tom de pele** (4), **penteado** (6) e **cor do cabelo** (6), todos com arte LPC. A aparência fica fixa depois da criação; mudar fica para a loja de cosméticos. Não há raças jogáveis nem trilha de evolução de classe na criação. Implementação: #155 (servidor), #157 (tela de criação) e #158 (bonecos no mundo).

## Skills

- ~~5 skills por classe.~~ Substituído: **muitas skills por classe**, numa barra de ação grande (decidido pelo Lucas em 2026-12-03, #233).
- Liberadas nos níveis **1, 5, 10, 15 e 20**; cada uma tem níveis de melhoria até o 30. *(proposta)*
- ~~Teclas 1–5~~ Substituído pela barra de ação de 24 espaços, com skills, buffs e consumíveis, teclas configuráveis e uso automático marcado com o clique direito (decidido pelo Lucas em 2026-12-03, #233; tamanho, teclas padrão e layout decididos por delegação, a revisar: `docs/design/2026-12-04-valores-provisorios-barra-de-acao.md`). Ataque básico automático no alvo.

**Skill inicial** (decidido pelo Lucas em 2026-12-03, #230): todo personagem novo nasce com a skill inicial da classe já aprendida, no espaço 1 da barra e pronta para usar contra os mobs iniciais; o personagem antigo que não a tem a recebe ao entrar. Decidido por delegação, a revisar: a skill inicial do Healer é o Lampejo do Cetro, que desce para o nível 1 (a do nível 1 dele era a cura); os mestres de classe não oferecem mais a skill inicial, só as seguintes; custo e recarga das quatro skills iniciais baixaram. Ver `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`.

## Combate

**Alvo selecionado** (decidido): o jogador anda com WASD, seleciona o alvo com clique ou Tab, o ataque básico é automático e as skills ficam nas teclas 1–5. Skills de área são lançadas num ponto do chão. O servidor valida alcance, recarga, custo de mana e linha de visão. Skills com mira direcional podem entrar depois, sem refazer a base.

**Todas as classes atacam à distância** (decidido pelo Lucas em 2026-12-03, #229): nenhuma classe precisa encostar no alvo. As classes físicas lançam o golpe, que viaja até o alvo (o corte da espada do DK corre pelo ar); o tipo de dano continua físico ou mágico. O servidor usa a mesma regra de alcance e de linha de visão para todas. Os alcances (DK 3, Healer 4, Mago 5, Arqueiro 6 tiles) e o efeito do golpe desenhado em código por tipo (corte, perfuração, impacto, magia) foram decididos por delegação, a revisar: ver `docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md`. A regra vale também para SK e Assassino quando entrarem.

**Macro de caça** (decidido pelo Lucas em 2026-12-03, #232): recurso oficial de auto-farm, no estilo do Lineage 2. O jogador marca na barra de ação as skills, os buffs e os consumíveis de uso automático e liga o macro, que caça sozinho em volta do ponto de partida, com o jogo aberto, pelas mesmas ações validadas pelo servidor. Decidido por delegação, a revisar: liberado desde o nível 1, de graça, raio máximo de 15 tiles, sem trocar de zona nem ligar em zona segura, para ao morrer, sem limite de tempo e sem mudar a economia. Ver `docs/design/2026-12-04-valores-provisorios-macro-de-caca.md` e `docs/tecnico/macro-de-caca.md`.

## Equipamento

- Espaços: **mão principal, mão secundária, elmo, torso, perna, luva, bota e capa** (8). A arma de duas mãos vai na mão principal e bloqueia a secundária. *(proposta)*
- **Set novo a cada 5 níveis** e **arma nova a cada 10 níveis**.
- Na base, sets e armas vêm como **recompensa de missão**. Drops e crafting ficam para depois. *(proposta)*
- **O equipamento aparece no boneco, desenhado em camadas** (decidido): corpo, perna, torso, luva, bota, elmo, capa e arma. As camadas são reaproveitadas por todas as classes.

## Progressão

- Experiência principalmente de missões, com um pouco dos monstros. Assim ninguém trava por ter pulado ou falhado uma missão. *(proposta)*
- Atributos fixos por classe, crescendo a cada nível (estilo Lineage 2), sem distribuição de pontos na base. Distribuir pontos, como no MU, pode entrar depois. *(proposta)*
- Morte: perde uma parte da experiência do nível atual, sem perder itens, e renasce na cidade da região. *(proposta)*

## Multijogador (mínimo para ser MMO)

- Ver os outros jogadores no mundo.
- Chat local e chat de grupo.
- Grupo (party) de até 5 jogadores, com experiência e progresso de missão compartilhados. *(proposta)*

## Fora da base

Crafting, refino e encantamento, drops, comércio entre jogadores, PvP, guildas e guerra de guildas, níveis 30–50 e grinding, as classes SK, Assassino e Mago das sombras, casas e mobile.

Nota (2026-12-04, #236): a **troca direta** entre dois jogadores próximos (só itens, com dupla confirmação) entrou na base pela #236, **decidido por delegação, a revisar** pelo dono; ver `docs/tecnico/2026-12-04-troca-entre-jogadores.md` e `docs/design/2026-12-04-valores-provisorios-troca.md`. Loja de NPC, leilão e moeda continuam fora.

Nota (2026-12-04, #238): o **PvP** com marcação (nome roxo) e karma (nome vermelho), no estilo do Lineage 2, entrou pela #238 **a partir do nível 20**, fora das zonas seguras, **decidido por delegação, a revisar** pelo dono; com karma, a morte perde o dobro da experiência e pode derrubar um item, a única exceção a "a morte não perde itens". Ver `docs/tecnico/pvp.md` e `docs/design/2026-12-04-valores-provisorios-pvp.md`. Guildas e guerra de guildas continuam fora.

Nota (2026-12-04, #237): a **loja de jogador** (venda ou compra, parado em zona segura, com título sobre a cabeça, negócio atômico e taxa) e o **ouro** (o item `ouro`, tipo `moeda`, que os monstros dão a quem recebe o abate) entraram na base pela #237, **decididos por delegação, a revisar** pelo dono; ver `docs/tecnico/2026-12-04-lojas-de-jogador.md` e `docs/design/2026-12-04-valores-provisorios-lojas.md`. Loja de NPC e leilão continuam fora.

## Anti-objetivos

- Copiar ativos, nomes ou mapas dos jogos de referência.
- Passar meses construindo sem nada jogável com os amigos.
- Começar pelos sistemas avançados (crafting, PvP) antes da base estar divertida.
