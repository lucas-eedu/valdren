# Valores provisórios das missões principais do ato 2, "O Vau"

Data: 2026-12-02

> **Revisto na #222 (cadeia única).** A experiência, os níveis mínimos e a ordem destas missões mudaram, e a `juncos-do-vau` e a `ferro-roubado` entraram no ato entre a `olhos-sobre-o-vau` e a `o-acampamento-do-vau`. O que vale agora está em `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md`.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.4b (issue #80). Tudo aqui é dado: `data/quests.json`, `data/items.json` e `data/dialogs.json` (os três com `"provisorio": true`) e o ponto do acampamento gravado por `tools/gerar-zonas-rascunho.cs` no Vau do Tharn (comentário `PROVISÓRIO, tarefa 8.4b`). Trocar um texto ou número é editar o arquivo de `data/`; trocar o ponto é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Coordenadas em tiles, (coluna, fileira).

## O que é decidido e não muda aqui

- O ato 2 "O Vau", níveis 4 a 7: a Capitã manda atacar o acampamento no Vau do Tharn; Brask, o Meio-Nome, cai, e com ele aparece uma carta: alguém paga pelas pedras com marcas do antigo reino; o Velho Tobias reconhece as marcas, que são da torre de vigia nas colinas, onde os guardas do rei acenderam o alarme na Noite das Cinzas (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 4).
- A pergunta de quem paga pelas pedras fica plantada para depois, sem resposta (mesma seção).
- 12 missões principais na região, 4 por ato.
- Os papéis dos NPCs: a Capitã dá as principais; o Velho Tobias é a memória da vila.
- As zonas e as faixas: Vila de Tharn (segura) e Vau do Tharn (3–5); Brask é o chefe do Vau, nível 5; os cinco tipos de objetivo; o tom sério do mundo.

Nada abaixo contradiz isso. Nenhuma mecânica, campo de dados, mensagem ou migração entrou com esta tarefa, e ela não mudou o protocolo. A #131 também não trouxe mensagem nova, migração nem mudança de protocolo, mas mudou regras: a carga passou a aceitar item do tipo `missao` como recompensa e a permitir o mesmo item de `coletar` em duas missões pela exceção do encadeamento, e a entrega passou a recontar o `coletar` das outras missões ativas pelos itens que saíram e entraram. Os detalhes estão em `docs/tecnico/missoes.md` (Recompensas e Missões principais do ato 2) e em `docs/tecnico/formato-de-dados.md`. O comportamento de chefe do Brask (tarefa 8.7: fase de 50 % com 2 Saqueadores e a Fúria do Meio-Nome, perseguição 8) está em `docs/design/2026-12-02-valores-provisorios-chefes.md`.

## As 4 missões

Todas `principal`, encadeadas: cada uma exige a anterior (`requiredQuests`), e a primeira exige a `ferro-e-pedra`, a última do ato 1.

| # | id | Nome | Quem dá → recebe | Nível mín. | Pré-requisito | Objetivos | Exp. | Itens |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 5 | `olhos-sobre-o-vau` | Olhos sobre o Vau | Capitã → Capitã | 4 | `ferro-e-pedra` | ir até `acampamento-do-vau` | 500 | nenhum |
| 6 | `o-acampamento-do-vau` | O Acampamento do Vau | Capitã → Capitã | 4 | `olhos-sobre-o-vau` | derrotar 8 `saqueador`; derrotar 4 `saqueador-arqueiro` | 960 | nenhum |
| 7 | `o-meio-nome` | Brask, o Meio-Nome | Capitã → Capitã | 5 | `o-acampamento-do-vau` | chefe `brask-o-meio-nome`; coletar 1 `carta-de-brask` (queda do Brask a 100 %) | 1 400 | 1 `carta-de-brask` |
| 8 | `as-marcas-da-carta` | As Marcas da Carta | Capitã → Velho Tobias | 5 | `o-meio-nome` | falar com `velho-tobias`; coletar 1 `carta-de-brask` (queda do Brask a 100 %, para recuperação) | 900 | nenhum |

Nenhuma dá equipamento: o set seguinte é o do nível 10, da tarefa 8.4c. A `o-meio-nome` devolve a carta como recompensa (#131, item de missão como recompensa decidido pelo dono em 2026-12-02), para ela chegar de fato ao Tobias.

Motivos: a Capitã dá as principais (papel decidido); o Tobias recebe a última porque é ele quem reconhece as marcas (fio decidido do ato). A 1ª é a ordem de atacar, com o reconhecimento do acampamento antes do ataque; a 2ª enfraquece o acampamento pelos monstros que já estão no Vau (13 saqueadores e 7 arqueiros nos pontos da tarefa 8.1a); a 3ª é o chefe, com a carta caindo dele a 100 % (o Brask reaparece, então quem perder a carta por inventário cheio volta e o derruba de novo: o `coletar` incompleto continua sorteando); a 4ª leva a carta ao Tobias, que fica com ela (o `coletar` exige a carta no inventário e a tira na entrega). Os níveis mínimos ficam dentro da faixa do ato (4–7) e da do Vau (3–5); 5 nas duas últimas por ser o nível do Brask. Os cinco tipos de objetivo aparecem: `ir_ate`, `derrotar`, `chefe`, `coletar` e `falar`.

## Textos (provisórios, tom sério)

Só com nomes já decididos: Capitã Mareth Ivenn, Velho Tobias, Olna, Vau do Tharn, Brask, o Meio-Nome, Noite das Cinzas, torre de vigia nas colinas e Regência. A pergunta de quem paga aparece na oferta e na conclusão da `o-meio-nome` e na conclusão da `as-marcas-da-carta`; nenhum texto a responde.

`olhos-sobre-o-vau`, "Olhos sobre o Vau":
- oferta: "A Olna tem razão: quem rouba pedra do reino rouba para alguém. Os saqueadores voltam todos para o mesmo lugar, um acampamento cercado na margem norte do Vau do Tharn, depois da ponte quebrada. Vou atacá-lo, e não ataco o que não vi. Atravesse o rio, chegue ao canto da paliçada e veja o que há lá dentro."
- andamento: "O acampamento fica na margem norte do Vau, depois da ponte quebrada. A ponte não passa: atravesse pelo vau raso, a oeste, ou pelo tronco caído, a leste."
- conclusão: "Paliçada de tronco, duas entradas, arqueiros nos cantos. Não é bando de estrada: é gente que pretende ficar. Então vamos tirá-los de lá."

`o-acampamento-do-vau`, "O Acampamento do Vau":
- oferta: "Com a gente que tenho, não tomo aquela paliçada de frente. Então vamos sangrá-la. Abata oito saqueadores e quatro dos arqueiros que vigiam o acampamento do Vau. Cada um que cai é um a menos ao lado do chefe deles quando chegar a hora."
- andamento: "Oito saqueadores e quatro arqueiros, no acampamento do Vau do Tharn. Os arqueiros primeiro, se puder: de longe eles matam mais."
- conclusão: "Os que sobraram já não dormem tranquilos. Os nossos ouviram um nome gritado lá dentro: Brask, a quem chamam de Meio-Nome. É ele quem manda naquele acampamento."

`o-meio-nome`, "Brask, o Meio-Nome":
- oferta: "Chegou a hora. Brask, o Meio-Nome, fica no centro do acampamento, entre as barracas. Derrube-o. E reviste o que ele carregar: quem compra pedra do reino paga a alguém, e quem paga deixa rastro."
- andamento: "Brask, no centro do acampamento do Vau. Traga o que ele tiver consigo, principalmente se for papel."
- conclusão: "Uma carta, de mão que sabe escrever. Promete prata por cada pedra com estas marcas, entregue no lugar de sempre. Não diz quem paga, nem para quê. E estas marcas copiadas na margem eu não sei ler. O Velho Tobias guarda as histórias que a família dele contava do reino; talvez saiba." (ajustada na #161, pela decisão da #133: Tobias nasceu depois da queda; proposta provisória)

`as-marcas-da-carta`, "As Marcas da Carta":
- oferta: "Leve a carta ao Velho Tobias e mostre a ele as marcas da margem. Se alguém em Tharn ainda as reconhece, é ele. Não fale disto com mais ninguém: quem paga por pedra do reino pode ter ouvidos dentro da paliçada."
- andamento: "O Velho Tobias, na casa do canto sudeste da vila. Mostre a ele as marcas da carta."
- conclusão (Tobias): "Deixe eu ver de perto. Esta marca eu conheço desde menino: os pedreiros do rei a gravavam nas pedras da torre de vigia das colinas. Foi de lá que os guardas acenderam o alarme na Noite das Cinzas. Alguém está desmontando aquela torre pedra por pedra, e alguém paga por isso. Quem, eu não sei. Deixe a carta comigo. Guardo o que esta vila já esqueceu, e isto também vou guardar. Diga à Capitã o que eu disse." (última frase trocada na #131: antes era "Leve a carta de volta à Capitã."; a carta fica com o Tobias, que guarda as histórias da família, decidido na #133; proposta provisória)

## Escolhas dos diálogos

Nenhum nó novo; as escolhas que já existiam e o "Até logo." final não mudam.

- `mareth-boas-vindas`, depois de "O que a carroça levava?" e antes de "Quem são os Desbravadores?": "Para onde os saqueadores levam as pedras?" (`aceitar_missao`, `olhos-sobre-o-vau`), "Vi o acampamento do Vau." (`entregar_missao`, `olhos-sobre-o-vau`), "Como tomamos o acampamento?" (`aceitar_missao`, `o-acampamento-do-vau`), "O acampamento está mais fraco." (`entregar_missao`, `o-acampamento-do-vau`), "É hora de enfrentar Brask?" (`aceitar_missao`, `o-meio-nome`), "Brask caiu. Ele levava isto." (`entregar_missao`, `o-meio-nome`) e "O que fazemos com a carta?" (`aceitar_missao`, `as-marcas-da-carta`).
- `tobias-inicio`, depois de "Trouxe a caixa da granja do norte." e antes de "Até logo.": "A Capitã mandou mostrar esta carta." (`entregar_missao`, `as-marcas-da-carta`).

## O item

`carta-de-brask`, "Carta de Brask", tipo `missao`, `stackable: false`, `maxStack: 1` (como `insignia-do-vigia` e `caixa-de-cartas`: a missão pede 1). É coletado pela `o-meio-nome` (queda do `brask-o-meio-nome` a 100 %) e pela `as-marcas-da-carta`, e é recompensa da `o-meio-nome` (#131): sai do inventário na entrega à Capitã e volta na mesma troca; na `as-marcas-da-carta` o `coletar` já vem completo pelo inventário, e a carta sai na entrega ao Tobias. As duas missões podem coletar o mesmo item pela exceção do encadeamento (`docs/tecnico/formato-de-dados.md`): a `as-marcas-da-carta` exige a `o-meio-nome`, que não se repete e dá a carta a todo personagem. Item novo em vez da `carta-do-comprador`: esta já é coletada pelas missões de teste e continua fora das missões reais.

Queda de recuperação (#131, valor provisório): o `coletar` da `as-marcas-da-carta` tem a queda do `brask-o-meio-nome` a 100 %, a mesma chance da `o-meio-nome`. Abandonar a missão tira a carta (regra de abandonar), e a `o-meio-nome` não se repete; com a queda, basta derrubar o Brask de novo com a missão aceita. A queda só sorteia com o `coletar` incompleto, então quem já tem a carta não recebe outra; como toda queda de chefe, vale para todos do crédito do chefe (#132).

## O ponto no Vau do Tharn

Margem norte, no canto sudoeste da paliçada do acampamento (contorno (64, 28) a (96, 56)), na trilha das fileiras 60 e 61, entre os javalis do vau norte (55, 62) e o arqueiro do portão (70, 64). Só se chega atravessando o rio, pelo vau raso ou pelo tronco caído. A coordenada do plano serviu sem ajuste (tile livre, fora de saída, fora da paliçada e alcançável da chegada dos Pastos).

| Ponto | Tipo | Tile | Detalhe |
| --- | --- | --- | --- |
| `local_acampamento` | `local` `acampamento-do-vau` | (64, 60) | raio 3 |

O `nextobjectid` do Vau subiu de 23 para 24.

## Experiência e a conta da curva

Regra do ato 1: principal ≈ 80 % do `experienceToNext` do nível mínimo. A 2ª (nível 4, 1 200 → 960) e a 3ª (nível 5, 1 750 → 1 400) seguem a regra; a 1ª é só deslocamento e reconhecimento (500, abaixo da regra); a 4ª é conversa na Vila, mas fecha o ato (900, cerca de metade do nível 5). Total do ato: **3 760**.

Experiência acumulada para cada nível (`data/levels.json`): nível 5 com 2 500, 6 com 4 250, 7 com 6 650, 8 com 9 800. Experiência por abate pela tabela da 3.5: saqueador e arqueiro 35 no nível 4 e 40 no 5; Brask 150; sem redução (diferença de nível abaixo de 3).

| Fonte | Exp. | Acumulado | Nível |
| --- | --- | --- | --- |
| Fim do ato 1 com as opcionais e a caça (conta de `2026-12-02-valores-provisorios-missoes-ato-1.md`) | — | ~2 510 | 5 |
| As 4 principais do ato 2 | 3 760 | ~6 270 | 6, a 380 do 7 |
| Abates das próprias missões: 8 saqueadores e 4 arqueiros nível 4–5 (~450), o Brask (150) e ~6 no caminho até ele, dentro do acampamento (~240) | ~840 | ~7 110 | 7 |
| Opcionais do Vau: `a-ponte-do-tharn` 150, `ferro-roubado` 240 e uma volta de `juncos-do-vau` 110 | 500 | ~7 610 | 7 |

Conclusão: com as opcionais da área o jogador fecha o ato no nível 7, com cerca de um terço do caminho para o 8; só com a linha principal e os abates dela (começando no nível 4, com 1 300), fecha no 6, a cerca de 750 do 7. Cumpre "termina o ato perto do nível 7". As missões ficam com cerca de 80 % do ganho do ato; com 20 minutos de caça normal no nível 6 (3 600 por hora), perto dos 70 % da premissa da 3.5.

## Pendências para o Lucas revisar

Nenhuma bloqueia o jogo; todas se trocam editando `data/` ou o script das zonas.

- A carta indo de fato ao Tobias (#131): a recompensa da `o-meio-nome` (1 `carta-de-brask`, com os mesmos 1 400 de experiência), o `coletar` da `as-marcas-da-carta`, a queda de recuperação do Brask a 100 % e a nova última frase do Tobias. A experiência da `as-marcas-da-carta` (900) e o andamento não mudaram.
- A 1ª missão como reconhecimento (`ir_ate`) da ordem de atacar, em vez de uma missão só de conversa.
- O item novo `carta-de-brask` no lugar da `carta-do-comprador`, que continua reservada às missões de teste.
- O ponto `acampamento-do-vau` em (64, 60), os textos e a experiência (3 760 no ato).
- O comportamento de chefe do Brask entrou na tarefa 8.7 (issue #84, ver `docs/design/2026-12-02-valores-provisorios-chefes.md`); o percurso do ato 2 passou sem ajuste, no mesmo nível 15 e sem a cura antes do Brask.
- Força dos grupos do acampamento. O que o teste mostrou: o percurso do ato 2 precisou subir do nível 10 para o 15, porque o mago no nível 10 morria nos grupos agressivos do acampamento. Limitações do teste: sem regeneração, só com ataque básico e puxando sempre o monstro de menor id, então ele é mais duro que um jogador de verdade. Pergunta: os grupos do acampamento (saqueadores e arqueiros agressivos, arqueiros com alcance 5) são pesados demais para um personagem nos níveis 4–5, sobretudo o mago? Cabe rever a força deles ou a quantidade pedida na `o-acampamento-do-vau` (8 + 4)? Nesta issue os dados ficam como estão.
