# Valores provisórios da cadeia principal única dos Campos de Tharn

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas**. Entrou com a issue #222. O jogo ter só a linha de missão principal, com cada missão levando à seguinte, foi **decidido pelo Lucas em 2026-12-03**. Todo o resto deste documento foi **decidido por delegação (2026-12-03, #222), a revisar**: quais secundárias e repetíveis entram e onde, a remoção das outras, a cadeia até o nível 10, o quadro de avisos desativado e o descarte dos itens que saíram do jogo. Três escolhas dos testes e dos dados foram **aceitas por delegação (2026-12-04), a revisar**; estão na seção do mesmo nome, no fim.

Tudo aqui é dado: `data/quests.json`, `data/dialogs.json` e `data/items.json` (os três com `"provisorio": true`). Trocar um texto ou número é editar o arquivo de `data/`. Nenhuma zona, NPC ou curva de nível mudou: `data/zones/`, `data/geracao/`, `data/npcs.json` e `data/levels.json` ficam como estavam.

## A cadeia

19 missões, todas `principal`, na ordem do arquivo. Cada uma exige a anterior (`requiredQuests`); a primeira não exige nenhuma. Quando quem recebe uma missão não é quem dá a próxima, o texto de conclusão manda o jogador ao NPC da próxima.

| # | Missão | Dá → recebe | Origem | Zona | Por que entra aqui |
| --- | --- | --- | --- | --- | --- |
| 1 | `chegada-a-tharn` | Mareth → Mareth | principal | Vila | Abertura do ato 1 |
| 2 | `coelhos-dos-pastos` | Mareth → Mareth | principal | Pastos | Comida para a paliçada |
| 3 | `erva-para-o-templo` | Doran → Doran | secundária | Pastos | Vila superlotada e com feridos; usa os 4 pontos de coleta de erva dos Pastos |
| 4 | `a-carroca-roubada` | Mareth → Mareth | principal | Pastos | Ato 1 |
| 5 | `ferro-e-pedra` | Mareth → Olna | principal | Pastos | Fim do ato 1, set do nível 5 |
| 6 | `olhos-sobre-o-vau` | Mareth → Mareth | principal | Vau | Abertura do ato 2 |
| 7 | `juncos-do-vau` | Doran → Doran | repetível, vira etapa | Vau | Doran prepara o templo para os feridos do ataque; usa os 4 pontos de coleta de junco do Vau |
| 8 | `ferro-roubado` | Olna → Olna | secundária | Vau | A forja arma o posto antes do ataque, com ferro tirado dos saqueadores |
| 9 | `o-acampamento-do-vau` | Mareth → Mareth | principal | Vau | Ato 2 |
| 10 | `o-meio-nome` | Mareth → Mareth | principal | Vau | Chefe Brask |
| 11 | `as-marcas-da-carta` | Mareth → Tobias | principal | Vila | Fim do ato 2 |
| 12 | `a-insignia-do-vigia` | Tobias → Tobias | secundária | Colinas | Tobias acabou de reconhecer as marcas da torre; a insígnia amarra a história da família à Noite das Cinzas |
| 13 | `o-sinal-nas-colinas` | Mareth → Mareth | principal | Colinas | Abertura do ato 3 |
| 14 | `espigas-das-granjas` | Mareth → Mareth | repetível, vira etapa | Granjas | Retoma a fome da vila e apresenta as Granjas e o boato dos mortos |
| 15 | `a-casa-da-granja-norte` | Tobias → Tobias | secundária | Granjas | A família de Tobias tinha terra nas Granjas |
| 16 | `os-mortos-das-granjas` | Mareth → Mareth | principal | Granjas | Ato 3 |
| 17 | `o-rastro-ate-a-mata` | Mareth → Mareth | principal | Orla | Ato 3 |
| 18 | `pedra-que-anda` | Olna → Olna | secundária | Orla | Os guardiões de pedra guardam o santuário; Olna estuda os núcleos antes do ataque ao Arauto |
| 19 | `o-arauto-cinzento` | Mareth → Mareth | principal | Orla | Chefe da região, set e arma do nível 10, saída para o Posto Ardun |

Os atos ficam assim: ato 1 com as missões 1 a 5, ato 2 com as 6 a 11 e ato 3 com as 12 a 19 (a `a-insignia-do-vigia` conta no ato 3; ver "Aceito por delegação (2026-12-04), a revisar").

## O que saiu, e por quê

As 10 missões abaixo foram removidas de `data/quests.json`, junto com as escolhas de aceitar e entregar delas em `data/dialogs.json`.

| Missão | Motivo |
| --- | --- |
| `a-dobradica-de-tobias` | Recado de fala sem relação com a história dos atos |
| `os-nomes-do-altar` | Recado de fala; a cadeia já apresenta o Tobias em `as-marcas-da-carta` |
| `o-moinho-do-pai` | Visita sem desdobramento; o moinho continua no mapa como paisagem |
| `a-ponte-do-tharn` | Visita sem desdobramento; a ponte continua no mapa como paisagem (e é citada em `olhos-sobre-o-vau`) |
| `mordidas-de-lobo` | Caça avulsa; não acrescenta à história das colinas |
| `descanso-aos-mortos` | Repete `os-mortos-das-granjas` (mesmo monstro, mesmo motivo) |
| `paginas-do-culto` | Repete o papel de `o-rastro-ate-a-mata` (acólitos na Orla) |
| `javalis-nas-cercas` | Repetível genérica do quadro |
| `peles-para-o-inverno` | Repetível genérica do quadro |
| `acolitos-na-trilha` | Repetível genérica do quadro; repete `o-rastro-ate-a-mata` |

Os itens que ficaram órfãos saíram de `data/items.json`: `pele-de-lobo` e `pagina-do-culto`. Os pontos `local` do moinho e da ponte ficam nos mapas como paisagem. Todos os pontos `coleta` continuam servindo a alguma missão da cadeia.

## Experiência e nível mínimo

A curva de `data/levels.json` não muda: do 1 ao 10 são 18 750 de experiência (limiares acumulados: nível 2 = 150, 3 = 550, 4 = 1 300, 5 = 2 500, 6 = 4 250, 7 = 6 650, 8 = 9 800, 9 = 13 800, 10 = 18 750). A soma das recompensas da cadeia é exatamente 18 750: **só as recompensas de missão** levam o personagem ao nível 10 na entrega do Arauto Cinzento, sem caça obrigatória, e cada missão é aceita com o nível mínimo já alcançado pelas anteriores. A experiência dos abates (cerca de 2 000 no total, com Brask e o Arauto) fica de folga para a perda por morte.

| # | Missão | Nível mínimo (antes) | Experiência (antes) | Acumulado | Nível depois |
| --- | --- | --- | --- | --- | --- |
| 1 | `chegada-a-tharn` | 1 (1) | 100 (50) | 100 | 1 |
| 2 | `coelhos-dos-pastos` | 1 (1) | 150 (120) | 250 | 2 |
| 3 | `erva-para-o-templo` | 2 (2) | 200 (80) | 450 | 2 |
| 4 | `a-carroca-roubada` | 2 (2) | 350 (320) | 800 | 3 |
| 5 | `ferro-e-pedra` | 3 (3) | 600 (600) | 1 400 | 4 |
| 6 | `olhos-sobre-o-vau` | 4 (4) | 500 (500) | 1 900 | 4 |
| 7 | `juncos-do-vau` | 4 (3) | 600 (110) | 2 500 | 5 |
| 8 | `ferro-roubado` | 5 (4) | 800 (240) | 3 300 | 5 |
| 9 | `o-acampamento-do-vau` | 5 (4) | 1 000 (960) | 4 300 | 6 |
| 10 | `o-meio-nome` | 5 (5) | 1 400 (1 400) | 5 700 | 6 |
| 11 | `as-marcas-da-carta` | 5 (5) | 950 (900) | 6 650 | 7 |
| 12 | `a-insignia-do-vigia` | 6 (6) | 1 000 (480) | 7 650 | 7 |
| 13 | `o-sinal-nas-colinas` | 7 (7) | 1 150 (1 500) | 8 800 | 7 |
| 14 | `espigas-das-granjas` | 7 (6) | 1 000 (360) | 9 800 | 8 |
| 15 | `a-casa-da-granja-norte` | 7 (7) | 1 200 (630) | 11 000 | 8 |
| 16 | `os-mortos-das-granjas` | 7 (7) | 1 400 (2 000) | 12 400 | 8 |
| 17 | `o-rastro-ate-a-mata` | 8 (8) | 1 400 (2 300) | 13 800 | 9 |
| 18 | `pedra-que-anda` | 9 (9) | 1 700 (990) | 15 500 | 9 |
| 19 | `o-arauto-cinzento` | 9 (9) | 3 250 (3 000) | 18 750 | 10 |

As do fim de cada zona fecham o nível da zona seguinte (Vau no 4–5, Colinas no 7, Granjas no 8, Orla no 9), e o Arauto fecha o 10. Os mínimos das missões incorporadas ficam dentro da faixa da zona delas (Pastos 1–3, Vau 3–5, Colinas 5–7, Granjas 6–8, Orla 8–10). O set do nível 5 continua na `ferro-e-pedra` e o set e a arma do nível 10 na `o-arauto-cinzento`; as recompensas de itens não mudaram.

Desde a #233 (decidido por delegação, 2026-12-04, a revisar), as duas primeiras missões também dão os tônicos provisórios, somados à experiência (que não muda): `chegada-a-tharn` dá 5 `tonico-de-cicatriz` e 5 `infusao-de-vigilia`; `coelhos-dos-pastos` dá 5 `tonico-de-cicatriz`. Personagens que já entregaram essas missões não recebem. Ver `docs/design/2026-12-04-valores-provisorios-barra-de-acao.md`.

## Do 10 ao 30

A cadeia chega até onde o conteúdo vai hoje: o nível 10, no Arauto Cinzento. Do 10 ao 20 ela continua quando o Bosque de Ysmer existir, com a mesma regra de "só as missões alcançam o nível 20"; até lá o jogador sobe por caça. Do 20 ao 30 a subida é por grind em pontos de caça (#232). A curva do 10 ao 30 em `data/levels.json` não muda nesta issue e será revista com essas regiões, porque não há conteúdo depois do nível 10 para calibrar.

## Textos novos ou ajustados

- `coelhos-dos-pastos`, conclusão: "Carne de verdade, enfim. Hoje ninguém dorme com fome em Tharn. Antes de voltar aos pastos, passe no templo: o Irmão Doran precisa de alguém que conheça o caminho do moinho."
- `erva-para-o-templo`, conclusão: "Boa erva, bem colhida. Com isto eu fecho ferida por uma semana. A Capitã mandou chamar você: alguma coisa aconteceu com as carroças do sul."
- `olhos-sobre-o-vau`, conclusão: acrescenta no fim "Mas não ataco com o templo despreparado. O Irmão Doran quer falar com você antes."
- `juncos-do-vau`, agora do Irmão Doran e sem a menção ao quadro. Oferta: "A Capitã vai atacar o acampamento do Vau, e ataque traz feridos. O chão do templo é pedra fria, e não tenho onde deitá-los. Os juncos do vau raso, a oeste da ponte quebrada, dão boas esteiras. Traga cinco feixes antes que o sangue chegue." Progresso: "Cinco feixes de junco, do vau raso a oeste da ponte quebrada, no Vau do Tharn." Conclusão: "Junco seco e bem cortado. Esta noite trançamos as esteiras. Passe na forja: a Olna também se prepara para o ataque, e ferro é o que mais lhe falta."
- `ferro-roubado`, conclusão: "Ferro do reino, bem trabalhado. Desperdício nas mãos deles. Agora a forja tem o que fazer, e o posto vai ao Vau com lâmina nova. A Capitã está à sua espera."
- `as-marcas-da-carta`, conclusão: o final "Diga à Capitã o que eu disse." vira "Antes de levar isto à Capitã, escute um pedido de velho."
- `a-insignia-do-vigia`, conclusão: acrescenta no fim "Agora vá à Capitã e conte o que eu disse das marcas da torre."
- `espigas-das-granjas`, agora da Capitã e sem a menção ao quadro. Oferta: "A torre pode esperar um dia; a vila não. No campo sul das Granjas Queimadas ainda nasce trigo, sem ninguém para colher. Traga seis espigas. Quem foi lá diz que os mortos andam entre as casas queimadas: não se demore." Progresso: "Seis espigas do campo sul das Granjas Queimadas. Não se demore entre as casas." Conclusão: "Pão de trigo de Tharn, depois de tantos anos. O Velho Tobias soube que você foi às Granjas e mandou chamar: a família dele tinha terra lá."
- `a-casa-da-granja-norte`, conclusão: acrescenta no fim "Agora vá à Capitã. Os mortos das Granjas não vão esperar."
- `o-rastro-ate-a-mata`, conclusão: acrescenta no fim "Antes de entrar, fale com a Olna: ela quer ver de perto essas pedras que andam."
- `pedra-que-anda`, conclusão: acrescenta no fim "Vá à Capitã. Ela não vai esperar o Arauto sair do santuário."
- Escolhas novas: na Capitã, "Do que a vila precisa agora?" (aceitar `espigas-das-granjas`) e "Trouxe as espigas das Granjas." (entregar), logo depois das escolhas de `o-sinal-nas-colinas`; no Irmão Doran, "Como preparo o templo para o ataque?" (aceitar `juncos-do-vau`) e "Trouxe os juncos do vau." (entregar), logo depois das de `erva-para-o-templo`.

## Quadro de avisos desativado

O quadro (`quadro-de-avisos-tharn`) continua em `data/npcs.json` e no mapa da Vila, sem missões. O nó `quadro-tharn-avisos` tem só o texto "Folhas pregadas na madeira, desbotadas pela chuva. Por cima de todas, um aviso novo: a guarda não paga mais por serviço avulso. Quem quer trabalho fala com a Capitã, no posto." e a escolha "Afastar-se.".

Motivo de desativar em vez de remover: as 6 zonas saem byte a byte do gerador, e vários testes de zona, de mundo e de aparência contam com o quadro; tirá-lo exigiria gerar a Vila de novo. O carregador continua exigindo que o quadro só dê missões `repetivel`; sem missões, ele não dá nenhuma.

## Itens que saem do jogo, na entrada

Ao entrar no mundo, o servidor descarta do inventário e do equipamento as entradas cujo item não existe mais em `data/items.json` e escreve uma linha de log por entrada:

- `Item '<id>' do espaço <N> do inventário do personagem <id> descartado: não existe em data/items.json.`
- `Item '<id>' do espaço <nome> do equipamento do personagem <id> descartado: não existe em data/items.json.`

A entrada segue com o resto. Nada é apagado do banco na entrada: a próxima gravação do personagem troca as linhas. As outras falhas da carga (espaço fora do intervalo ou repetido, quantidade fora do limite, item no espaço errado e as outras) continuam recusando a entrada, como antes. Motivo: um personagem com `pele-de-lobo` ou `pagina-do-culto` ficaria trancado fora do jogo. Detalhes técnicos em `docs/tecnico/inventario.md` e `docs/tecnico/equipamento.md`.

## O que continua igual

- O motor aceita as três categorias (`principal`, `secundaria`, `repetivel`) e o NPC do tipo `quadro`; só o conteúdo atual é todo `principal`. O diário mostra sempre o rótulo "Principal".
- Zonas, NPCs, monstros, curva de nível e recompensas de itens.

## Aceito por delegação (2026-12-04), a revisar

Três escolhas feitas na implementação, aceitas por delegação em 2026-12-04 e a revisar pelo Lucas:

- **A `a-insignia-do-vigia` fica no ato 3 dos testes.** Ela é dada pelo Tobias logo depois da `as-marcas-da-carta`, que fecha o ato 2, e é cumprida nas Colinas, a zona que abre o ato 3. Os testes de percurso (`MainQuestsAct3Tests`) a contam como a missão 12, a primeira do ato 3. Motivo: o lugar dela é decidido pela zona onde se joga, não por quem a dá; e o ato 2 termina com a carta lida, como antes.
- **O percurso de teste do ato 2 roda no nível 20 e espera as coletas reaparecerem.** O `Act2_Walkthrough_EndsWithTheTobiasReadingTheMarks` cria o personagem no nível 20, e o Vau tem só 4 pontos de coleta de junco para 5 feixes: o teste espera na Vila e volta ao Vau (`WaitInTheVillage` e `WaitForGatherRespawn`, 30 s de reaparecimento nos dados), e espera de novo (45 s) para os saqueadores abatidos pelo ferro voltarem antes do acampamento. Motivo: sem regeneração, com os juncos e o ferro antes do acampamento são 6 abates de saqueador a mais no Vau, e no nível 15 o mago morre no acampamento. O nível alto é só do teste; os níveis mínimos da cadeia não mudam.
- **`pedra-com-marca` e `carta-do-comprador` são exceção entre os itens de missão sem uso.** O teste `QuestItems_AreAllUsedByTheChain` exige que todo item de missão seja coletado ou dado por alguma missão da cadeia, menos esses dois, numa lista de exceção explícita. Motivo: são os itens de exemplo do inventário, de antes das missões, e vários testes de inventário, equipamento e carga os usam; tirá-los mexeria nesses testes sem ganho para o jogo.

Com a cadeia, `data/items.json` fica com 100 itens (87 equipamentos e 13 de missão) e `data/quests.json` com 19 missões; os testes de contagem (`EquipmentSetsTests.Items_CountsMatchTheRegion` e `ServerGameDataLoadingTests.TryLoad_RealData_SucceedsWithoutWritingErrors`) conferem esses números.
