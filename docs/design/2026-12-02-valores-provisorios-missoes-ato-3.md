# Valores provisórios das missões principais do ato 3, "O Sinal nas Colinas"

Data: 2026-12-02

> **Revisto na #222 (cadeia única).** A experiência, os níveis mínimos e a ordem destas missões mudaram, e entraram no ato a `a-insignia-do-vigia`, a `espigas-das-granjas`, a `a-casa-da-granja-norte` e a `pedra-que-anda`. O que vale agora está em `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md`.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.4c (issue #81). Tudo aqui é dado: `data/quests.json`, `data/items.json` e `data/dialogs.json` (os três com `"provisorio": true`) e os pontos gravados por `tools/gerar-zonas-rascunho.cs` nas Colinas do Vigia, nas Granjas Queimadas e na Orla da Mata (comentário `PROVISÓRIO, tarefa 8.4c`). Trocar um texto ou número é editar o arquivo de `data/`; trocar um ponto é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Coordenadas em tiles, (coluna, fileira).

> **Colinas refeitas (issue #149, 2026-12-03).** As Colinas do Vigia passaram a sair do gerador v2, em 96×96. As posições do `local` `torre-de-vigia` e da `coleta` `sinal-do-culto` mudaram (agora dentro do carimbo `torre-ruina`, no topo do platô principal) e ficam em `data/geracao/zonas/colinas-do-vigia.json`, resumidas em `2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`; os ids, o raio e o reaparecimento são os mesmos. As coordenadas das Colinas citadas abaixo são as do rascunho anterior.

## O que é decidido e não muda aqui

- O ato 3 "O Sinal nas Colinas", níveis 7 a 10: na torre de vigia das Colinas do Vigia o jogador acha o sinal de um culto que procura algo nas ruínas; nas Granjas Queimadas os primeiros mortos do antigo reino se levantam, sem que ninguém saiba por quê; o rastro leva ao santuário escondido na Orla da Mata; o Arauto Cinzento cai e deixa um pedaço de metal escuro com a marca da coroa; o jogador o leva à Capitã, e ela o manda ao Posto Ardun, no Bosque de Ysmer (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 4).
- Os textos plantam os fragmentos da coroa, o culto, os mortos que se levantam e a pergunta de quem paga pelas pedras, sem responder nenhuma delas (mesma seção).
- 12 missões principais na região, 4 por ato.
- Os papéis dos NPCs: a Capitã dá as principais; a Olna forja o equipamento.
- As zonas e as faixas: Colinas do Vigia (5–7), Granjas Queimadas (6–8) e Orla da Mata (8–10); o Arauto Cinzento é o chefe da Orla, nível 10, feito para grupo de 2 a 4; os cinco tipos de objetivo; o tom sério do mundo.
- O set e a arma do nível 10 de cada classe (tarefa 8.3, `docs/design/2026-12-02-valores-provisorios-equipamento.md`).

Nada abaixo contradiz isso. Nenhuma mecânica, campo de dados, mensagem ou migração entrou com esta tarefa; o protocolo continua 18. O comportamento de chefe do Arauto (tarefa 8.7, issue #84: fases de 66 % e 33 % com Mortos das Granjas, alvo por dano e a Chuva de Cinzas) está em `docs/design/2026-12-02-valores-provisorios-chefes.md`.

## As 4 missões

Todas `principal`, encadeadas: cada uma exige a anterior (`requiredQuests`), e a primeira exige a `as-marcas-da-carta`, a última do ato 2.

| # | id | Nome | Quem dá → recebe | Nível mín. | Pré-requisito | Objetivos | Exp. | Itens |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 9 | `o-sinal-nas-colinas` | O Sinal nas Colinas | Capitã → Capitã | 7 | `as-marcas-da-carta` | ir até `torre-de-vigia`; coletar 1 `sinal-do-culto` (ponto de coleta, sem quedas) | 1 500 | nenhum |
| 10 | `os-mortos-das-granjas` | Os Mortos das Granjas | Capitã → Capitã | 7 | `o-sinal-nas-colinas` | derrotar 6 `morto-das-granjas`; ir até `cemiterio-das-granjas` | 2 000 | nenhum |
| 11 | `o-rastro-ate-a-mata` | O Rastro até a Mata | Capitã → Capitã | 8 | `os-mortos-das-granjas` | derrotar 6 `acolito-do-culto`; ir até `santuario-da-orla` | 2 300 | nenhum |
| 12 | `o-arauto-cinzento` | O Arauto Cinzento | Capitã → Capitã | 9 | `o-rastro-ate-a-mata` | chefe `arauto-cinzento`; coletar 1 `fragmento-de-metal-escuro` (queda do Arauto a 100 %) | 3 000 | set e arma do nível 10 da classe |

Motivos: a Capitã dá as principais (papel decidido) e recebe as 4 porque o fio do ato termina com o fragmento nas mãos dela e a ordem de ir ao Posto Ardun (decidido). Uma missão por passo do ato, uma zona por missão, na ordem das zonas (Colinas 5–7, Granjas 6–8, Orla 8–10). Níveis mínimos dentro do ato (7–10): 7 nas duas primeiras, 8 na Orla, 9 no Arauto (nível 10, feito para grupo). Os 6 mortos e os 6 acólitos ficam na linha dos 6 a 8 abates das outras missões; não colidem com `descanso-aos-mortos` nem com `acolitos-na-trilha` (só itens de `coletar` não podem se repetir). O fragmento cai a 100 % e o Arauto reaparece (5 min), então quem perder o fragmento volta e o derruba de novo.

## A recompensa da `o-arauto-cinzento`

Os itens do nível 10 da tarefa 8.3 (issue #83), `quantity: 1`, cada um com `classId`; só os da classe do personagem chegam a ele (`QuestRules.RewardItemsFor`). A arma do DK e do Healer inclui o escudo, como no documento do equipamento.

- `dk`: `elmo-da-vigilia`, `couraca-da-vigilia`, `grevas-da-vigilia`, `manoplas-da-vigilia`, `botas-da-vigilia`, `manto-da-vigilia`, `espada-da-vigilia`, `escudo-da-vigilia`.
- `arqueiro`: `elmo-da-orla`, `cota-da-orla`, `perneiras-da-orla`, `bracadeiras-da-orla`, `botas-da-orla`, `capa-da-orla`, `arco-da-orla`.
- `mago`: `capuz-da-brasa`, `veste-da-brasa`, `calcas-da-brasa`, `luvas-da-brasa`, `botas-da-brasa`, `manto-da-brasa`, `cajado-da-brasa`.
- `healer`: `elmo-do-relicario`, `cota-do-relicario`, `perneiras-do-relicario`, `luvas-do-relicario`, `botas-do-relicario`, `manto-do-relicario`, `cetro-do-relicario`, `escudo-do-relicario`.

O carregador aceitou todos os `classId` (cada item permite a classe que o recebe).

## Textos (provisórios, tom sério)

Só com nomes já decididos: Capitã Mareth Ivenn, Velho Tobias, Olna, Colinas do Vigia, torre de vigia, Granjas Queimadas, Orla da Mata, Bosque de Ysmer, Posto Ardun, Arauto Cinzento, Noite das Cinzas e Regência. O culto aparece pela primeira vez na linha principal na conclusão da `o-sinal-nas-colinas`; a pergunta de quem paga pelas pedras volta nas conclusões da 1ª e da 4ª; os mortos que se levantam, na conclusão da 2ª ("ninguém sabe por quê"); a coroa, só como "marca da coroa" no fragmento. Nenhum texto diz quem paga, por que os mortos se levantam nem para que serve o fragmento, e nenhum dá nome ao que ele é.

`o-sinal-nas-colinas`, "O Sinal nas Colinas":
- oferta: "O Tobias reconheceu as marcas: são da torre de vigia das Colinas do Vigia. Quem desmonta aquela torre pedra por pedra não faz isso por acaso. Suba as colinas, entre na torre e veja quem anda por lá. Se deixaram alguma coisa, traga para mim."
- andamento: "A torre fica em cima da elevação, a oeste das Colinas do Vigia. Sobe-se pela rampa sul ou pela rampa leste. Procure lá dentro o que não for pedra do rei."
- conclusão: "Uma pedra da torre, raspada e pintada de novo com cinza. Esse sinal não é do rei nem de saqueador. Os nossos falaram de gente de capuz rezando entre as ruínas, gente que não foge de ninguém. Um culto, então, e ele procura alguma coisa naquelas pedras. Se é ele quem paga pelas pedras, ainda não sei."

`os-mortos-das-granjas`, "Os Mortos das Granjas":
- oferta: "Quem volta das Granjas Queimadas conta a mesma coisa: os mortos andam. Não são saqueadores nem bichos; são os que caíram ali na Noite das Cinzas, e agora não descansam. Derrube seis deles e chegue ao cemitério, no canto nordeste das Granjas. Quero saber de onde eles saem."
- andamento: "Seis mortos nas Granjas Queimadas, e depois o cemitério do canto nordeste, atrás do muro de pedra. Eles são lentos, mas não param."
- conclusão: "Covas abertas, e as lápides com a marca do antigo reino. São os primeiros mortos do reino que se levantam, e ninguém sabe por quê. No muro do cemitério, o mesmo sinal de cinza da torre, e pegadas que saem dali para o norte, na direção da Orla da Mata. Se foi o culto que os acordou, ninguém sabe dizer."

`o-rastro-ate-a-mata`, "O Rastro até a Mata":
- oferta: "As pegadas do cemitério vão para a Orla da Mata, onde começa o Bosque de Ysmer. Os acólitos do culto andam pelas trilhas de lá, sempre em dois. Abata seis deles e siga o rastro até onde ele levar. Um culto que se esconde no mato tem o que esconder."
- andamento: "Seis acólitos nas trilhas da Orla da Mata. O rastro some na mata a oeste: procure uma passagem estreita entre as árvores."
- conclusão: "Um santuário escondido na mata, de muro de pedra, com guardiões de pedra na entrada. Lá dentro reza um sacerdote de cinza que já não respira; os acólitos o chamam de Arauto Cinzento. Se alguém sabe o que o culto procura nas ruínas, é ele."

`o-arauto-cinzento`, "O Arauto Cinzento":
- oferta: "O Arauto Cinzento é um morto que reza, e o culto inteiro obedece a ele. Sozinho, ninguém volta daquele santuário. Junte quem puder, entre e derrube-o. O que ele guardar, traga para mim."
- andamento: "O Arauto, no centro do santuário escondido da Orla da Mata. Leve companhia: ele não cai fácil."
- conclusão: "Metal escuro, frio mesmo ao sol, com a marca da coroa. Era isto que o Arauto guardava, e talvez seja isto que o culto procura nas ruínas. Pode haver outros pedaços, e quem paga pelas pedras talvez também os procure. Isto vai para a Regência. Você vai para o norte: apresente-se no Posto Ardun, no Bosque de Ysmer. E leve o que a Olna forjou para você; ela não saiu da forja desde que você partiu para as colinas."

## Escolhas do diálogo

Nenhum nó novo; as escolhas que já existiam e o "Até logo." final não mudam. No nó `mareth-boas-vindas`, depois de "O que fazemos com a carta?" e antes de "Quem são os Desbravadores?":

- "O Tobias reconheceu as marcas." (`aceitar_missao`, `o-sinal-nas-colinas`)
- "Estive na torre de vigia." (`entregar_missao`, `o-sinal-nas-colinas`)
- "O que se ouve das Granjas Queimadas?" (`aceitar_missao`, `os-mortos-das-granjas`)
- "Os mortos das Granjas não descansam." (`entregar_missao`, `os-mortos-das-granjas`)
- "Para onde vai o rastro?" (`aceitar_missao`, `o-rastro-ate-a-mata`)
- "Achei o santuário na Orla da Mata." (`entregar_missao`, `o-rastro-ate-a-mata`)
- "Quem guarda o santuário?" (`aceitar_missao`, `o-arauto-cinzento`)
- "O Arauto Cinzento caiu. Ele guardava isto." (`entregar_missao`, `o-arauto-cinzento`)

## Os itens

- `sinal-do-culto`, "Sinal do Culto", tipo `missao`, `stackable: false`, `maxStack: 1` (a missão pede 1, como `insignia-do-vigia`). Coletado só pela `o-sinal-nas-colinas`, no ponto de coleta da torre.
- `fragmento-de-metal-escuro`, "Fragmento de Metal Escuro", tipo `missao`, `stackable: false`, `maxStack: 1` (como `carta-de-brask`). Coletado só pela `o-arauto-cinzento`, por queda do `arauto-cinzento` a 100 %. Nome descritivo de propósito: o texto diz que tem a marca da coroa, sem dar nome ao que ele é.

Nenhum dos dois é recompensa; `pedra-com-marca` e `carta-do-comprador` continuam fora das missões reais.

## Os pontos nas zonas

As coordenadas do plano serviram sem ajuste: todos em tile livre, fora de saída e alcançáveis da chegada (testes das zonas).

| Zona | Ponto | Tipo | Tile | Detalhe | Onde |
| --- | --- | --- | --- | --- | --- |
| Colinas do Vigia | `local_torre` (id 16) | `local` `torre-de-vigia` | (40, 74) | raio 3 | centro do interior da torre (o tile de referência da torre) |
| Colinas do Vigia | `sinal_torre` (id 17) | `coleta` `sinal-do-culto` | (37, 71) | 30 s | canto noroeste do interior da torre |
| Granjas Queimadas | `local_cemiterio` (id 26) | `local` `cemiterio-das-granjas` | (140, 20) | raio 3 | interior do cemitério, entre os dois grupos de mortos e ao norte do portão |
| Orla da Mata | `local_santuario` (id 17) | `local` `santuario-da-orla` | (56, 92) | raio 2 | clareira do santuário, logo depois da boca do corredor escondido, fora do muro |

O `nextobjectid` subiu de 16 para 18 nas Colinas, de 26 para 27 nas Granjas e de 17 para 18 na Orla. A torre continua sem ponto de monstro no interior; o santuário só se alcança pelo corredor escondido, também até o ponto novo.

> **Nota (issue #150, 2026-12-03):** as Granjas Queimadas passaram ao gerador v2 (96×96) e as posições nelas mudaram; os ids, os raios e os níveis são os mesmos. O `local_cemiterio` fica agora em (85, 15), logo ao sul do portão do cemitério, fora dele, entre os dois grupos de mortos. Posições atuais em `docs/design/2026-12-03-valores-provisorios-granjas-queimadas-v2.md`.

> **Nota (2026-12-03, issue #151):** a Orla da Mata passou ao gerador v2 (96×96). As posições do `local_santuario`, dos acólitos, dos guardiões e do Arauto mudaram (o santuário agora é o carimbo `santuario-arauto`, numa clareira da mata do noroeste, sem muro nem corredor escondido); os ids, as quantidades, os raios e os níveis são os mesmos. Posições novas em `docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md`.

## Experiência e a conta da curva

Regra: principal entre 50 % e 70 % do `experienceToNext` do nível mínimo (7 → 3 150, 8 → 4 000, 9 → 4 950), abaixo dos 80 % dos atos 1 e 2 porque os monstros dos níveis 7 a 10 dão bem mais por abate. Total do ato: **8 800** (1 500 + 2 000 + 2 300 + 3 000).

Experiência acumulada para cada nível (`data/levels.json`): 7 com 6 650, 8 com 9 800, 9 com 13 800, 10 com 18 750, 11 com 24 750. Experiência por abate (`experience + experiencePerLevel × (nível − 1)`, a mesma conta da tabela da 3.5): acólito 70 no nível 7 e 77 no 8; morto 65 no 6, 72 no 7 e 79 no 8; guardião 121 no 10; Arauto 600; sem redução (diferença de nível abaixo de 3).

| Fonte | Exp. | Acumulado | Nível |
| --- | --- | --- | --- |
| Fim do ato 2 com as opcionais dos atos 1 e 2 (conta de `2026-12-02-valores-provisorios-missoes-ato-2.md`) | — | ~7 610 | 7 |
| As 4 principais do ato 3 | 8 800 | ~16 410 | 9 |
| Abates do caminho: 5 acólitos em volta da torre (~350), 6 mortos (~410) e ~4 no cemitério (~320), 6 acólitos da Orla (~460), 2 guardiões da entrada (~240) e o Arauto (600) | ~2 380 | ~18 790 | 10 |

Conclusão: com as opcionais dos atos 1 e 2 e só a linha principal do ato 3 com os abates dela, o jogador fecha o ato no nível 10 (pouco acima dos 18 750). Só com as principais desde o começo (~5 900 no fim do ato 2), fecha no 9, a cerca de 1 650 do 10: uma secundária da Orla ou uns 20 minutos de caça no nível 9. Com todas as opcionais das Colinas, Granjas e Orla (4 950 de missões e ~2 700 de abates delas), passa do 11 (~26 900): o excesso vem das opcionais já existentes, não das principais (ver pendências).

## O teste do percurso

`MainQuestsAct3Tests` faz o ato inteiro sem rede, nas zonas reais, para as 4 classes, com um personagem que já concluiu os atos 1 e 2. Usa o **nível 25** (era 20 até a tarefa 8.7), com a cura do Irmão Doran (ação `curar`) antes de cada uma das três missões de combate. Motivo: no nível 15 (o do ato 2), mesmo com a cura, o mago morre nos mortos das Granjas e o DK e o arqueiro morrem no Arauto Cinzento; com o comportamento de chefe da 8.7 (ajudantes e Chuva de Cinzas), no nível 20 o mago morre no Arauto; o 25 é o menor nível, de 5 em 5, que passa nas 4 classes. O teste é mais duro que um jogador de verdade: sem regeneração entre os abates, só com o ataque básico e sozinho.

## Pendências para o Lucas revisar

Nenhuma bloqueia o jogo; todas se trocam editando `data/` ou o script das zonas.

- O set e a arma do nível 10 vêm na entrega à Capitã, com o texto dizendo que foi a Olna quem os forjou. A issue pede as duas coisas (levar o fragmento à Capitã e o set entregue pela Olna), e a recompensa sai de quem recebe a missão. Alternativas, se incomodar: a `o-arauto-cinzento` ser entregue à Olna (ela dá o set, mas a Capitã não recebe o fragmento nem manda ao Posto Ardun na mesma cena) ou um objetivo `falar` com a Olna na última missão (os objetivos não têm ordem, então dá para falar com ela antes do Arauto).
- O sinal e o fragmento saem do inventário na entrega (todo item de `coletar` sai; na 8.4c item `missao` não podia ser recompensa, regra que caiu na #131, e o conteúdo fica como está até a revisão); o fragmento "vai para a Regência" só no texto.
- As 4 missões recebidas pela Capitã, sem passar pelo Tobias ou pelo Irmão Doran.
- Os pontos (40, 74), (37, 71), (140, 20) e (56, 92), os textos, os itens novos e a experiência (8 800 no ato).
- A experiência da região com todas as opcionais passa do nível 11 no fim do ato 3: cabe rever a experiência das secundárias e repetíveis das Colinas, Granjas e Orla ou a dos monstros dos níveis 7 a 10, que já dão mais que os 55 e 60 estimados na 3.5.
- A força do Arauto e dos grupos de mortos para um jogador sozinho (ver "O teste do percurso"). O que o teste mostrou:
  - o percurso solo usou o **nível 20**, contra a faixa 7–10 do ato; com o comportamento de chefe da tarefa 8.7, passou a usar o **nível 25** (ver abaixo);
  - mesmo assim, precisou da cura do Irmão Doran antes de cada uma das três missões de combate;
  - no nível 15, com a cura, o mago morreu nos mortos das Granjas (com a vida cheia no começo da missão, como no acampamento do Vau, pendência do ato 2), e o DK e o arqueiro morreram no Arauto Cinzento;
  - o teste é mais duro que um jogador de verdade: sem regeneração entre os abates, só com o ataque básico e com o jogador sozinho. O Arauto é feito para grupo de 2 a 4;
  - com o comportamento de chefe (tarefa 8.7, issue #84: 4 Mortos das Granjas nível 8 chamados a 66 % e 33 % e a Chuva de Cinzas), no nível 20 o mago morreu no Arauto; o percurso subiu para o nível 25, o menor de 5 em 5 que passa nas 4 classes, sem mudar os dados (ver as Pendências de `docs/design/2026-12-02-valores-provisorios-chefes.md`).

  Pergunta ao Lucas: o Arauto e os grupos de mortos (em especial para o mago nas Granjas, na faixa 6–8) estão fortes demais para um jogador sozinho no nível do ato, ou isso fica assim até a 8.7 e o jogo em grupo?
