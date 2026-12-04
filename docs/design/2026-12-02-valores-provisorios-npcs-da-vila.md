# Valores provisórios dos NPCs da Vila de Tharn

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.2 (issue #77). Os NPCs ficam em `data/npcs.json` e os diálogos em `data/dialogs.json` (os dois com `"provisorio": true`); trocam editando só `data/`. As posições na Vila vêm do `tools/gerar-zonas-rascunho.cs` (marcadas como PROVISÓRIAS; a disposição final é da 8.1e) e vão para `data/zones/vila-de-tharn.tmj` pelo script. As regras técnicas da ação `curar` estão em `docs/tecnico/npcs-e-dialogos.md` (seção "Registro de ações").

## O que é decidido e não muda aqui

- NPCs, nomes e papéis da Vila (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 3): a Capitã Mareth Ivenn, o Irmão Doran (curandeiro do templo, renascimento e cura), Olna, a ferreira (entrega os sets de recompensa) e o Velho Tobias (conta a história da Noite das Cinzas).
- Premissa e tom do mundo (`docs/design/2026-12-01-mundo-e-historia.md`): a Noite das Cinzas, o rei que sumiu, a Regência do sul e os Desbravadores.

Nada abaixo contradiz isso. Os diálogos novos não dão nem recebem missão (as missões vêm na 8.4 e na 8.5), não explicam o que o rei fez com a coroa, não falam de fragmento, não revelam o culto e não dizem que os saqueadores levam ferro e pedra das ruínas (descoberta das missões).

## Posições na Vila

Posições substituídas na 8.1e; ver `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md`.

Terreiro de terra de (70, 70) a (89, 89). Já ocupados: entrada (80, 80), renascimento (72, 72), Capitã (84, 76), quadro de avisos (76, 76) e mestres em (74, 86), (77, 86), (83, 86) e (86, 86).

| NPC | Id | Tile | Motivo |
| --- | --- | --- | --- |
| Irmão Doran | `irmao-doran` | (74, 72) | A 2 tiles do renascimento: quem acorda ali vê o curandeiro, que é o "ponto de renascimento" do documento da região. |
| Olna, a ferreira | `olna-ferreira` | (88, 80) | Na borda leste do terreiro, longe da entrada, como uma forja de canto. |
| Velho Tobias | `velho-tobias` | (86, 72) | Canto nordeste, quieto, perto da Capitã sem ficar em cima dela. |

## Ação `curar`

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Efeito | Vida e mana cheias (`Vitals.RestoreFull`) | Pedido na issue. |
| Em combate | Recusa com `DialogRejected(InCombat)`; o diálogo fica aberto no mesmo nó | Pedido na issue; o mesmo padrão de recusa do `ensinar-skill`. "Em combate" é o estado de 5 s de `docs/tecnico/combate.md`. |
| Custo e recarga | Nenhum | A base não tem comércio nem moeda; a Vila é zona segura. |
| Mensagem visual | Só o `PlayerStatus` do fim do passo (e o estado periódico do grupo, que já lê a vida ao vivo); sem `EntityHealed` | Evita número de cura flutuante vindo de NPC, que o cliente não prevê. |
| Texto da recusa | "Você está em combate. Volte quando a luta acabar." | Curto, no tom dos avisos que já existem. |

## Capitã Mareth Ivenn

O nó inicial (`mareth-boas-vindas`) ganha duas escolhas, entre "Os coelhos foram abatidos." e "Até logo.", para não mudar os índices das que já existem. Os textos antigos não mudam.

| Escolha | Nó | Texto | Motivo |
| --- | --- | --- | --- |
| "Quem são os Desbravadores?" | `mareth-desbravadores` | "A Regência governa do sul o que restou do reino, e abriu o norte a quem quiser trabalhar por ele. Cada palmo retomado vale terra e título. Vocês são os Desbravadores. Eu cuido para que vivam o bastante para receber." | A premissa: os Desbravadores e a Regência, como no documento do mundo. |
| "Do que o posto precisa?" | `mareth-suprimentos` | "Comida e madeira. Chega mais gente do que a vila consegue alimentar, e tudo vem do sul, de carroça, pela estrada dos pastos. Os saqueadores atacam as carroças no caminho. Cada carroça perdida é uma semana de fome aqui dentro." | O problema do ato 1, sem revelar que os saqueadores levam ferro e pedra. |

Os dois nós têm "Voltar." (para `mareth-boas-vindas`) e "Até logo." (`fechar`).

## Irmão Doran

| Nó | Texto | Escolhas |
| --- | --- | --- |
| `doran-inicio` | "O templo é pouco mais que um telhado e uma mesa, mas aqui ninguém sangra sozinho. Sou o Irmão Doran. Se estiver ferido, deite ali e me deixe ver." | "Cuide dos meus ferimentos." (`curar`), "Que templo é este?" (`doran-templo`), "O que acontece com quem cai lá fora?" (`doran-renascimento`), "Até logo." (`fechar`) |
| `doran-templo` | "Era a capela da vila antes de Tharn ficar vazia. O telhado caiu, as paredes ficaram. Levantei o resto com as mãos que a Regência mandou. Não peço que reze. Peço que volte vivo." | "Voltar." (`doran-inicio`), "Até logo." (`fechar`) |
| `doran-renascimento` | "Quem cai nos campos acorda aqui, ao lado do altar, inteiro, mas com parte do que aprendeu lá fora perdida. Eu cuido do corpo. O resto, você recupera com o tempo. Só não volte para o mesmo erro." | "Voltar." (`doran-inicio`), "Até logo." (`fechar`) |

Motivo: curandeiro do templo, renascimento e cura (região, seção 3); a perda de experiência na morte já existe (`docs/tecnico/progressao.md`). Não dá nome a deus nem a religião, o que seria mundo novo. As poções do documento da região ficam para quando houver comércio.

## Olna, a ferreira

| Nó | Texto | Escolhas |
| --- | --- | --- |
| `olna-inicio` | "Cuidado com a bigorna. Sou Olna. Faço o que dá com o ferro que chega, e chega pouco." | "Por que falta ferro?" (`olna-ferro`), "O que você forja?" (`olna-sets`), "Até logo." (`fechar`) |
| `olna-ferro` | "Ferro novo vem do sul, nas mesmas carroças da comida. O que havia por aqui ficou nas ruínas, enferrujando desde a Noite das Cinzas. Quando uma carroça não chega, a forja esfria." | "Voltar." (`olna-inicio`), "Até logo." (`fechar`) |
| `olna-sets` | "Armadura não é para quem só passa. Quando alguém ajuda o posto, a Capitã me avisa, e eu preparo um conjunto à medida, conforme o ofício de cada um. Faça o seu trabalho lá fora e volte quando ela mandar." | "Voltar." (`olna-inicio`), "Até logo." (`fechar`) |

Motivo: Olna entrega os sets de recompensa (região, seções 3 e 5); a entrega real vem nas missões da 8.4. Não fala de conserto (a base não tem desgaste) nem de venda.

## Velho Tobias

Os textos seguem a decisão da #133 (2026-12-02): a Noite das Cinzas foi há duzentos anos, e Tobias nasceu depois dela. A família dele ficou em Tharn depois da queda; ele é o mais velho dos nascidos ali e guarda as histórias que a família contava. Ajuste feito na #161. Os textos continuam **proposta provisória, a revisar pelo Lucas**.

| Nó | Texto | Escolhas |
| --- | --- | --- |
| `tobias-inicio` | "Senta, se quiser. Sou Tobias. Nasci nesta vila, quando ainda havia gente de Tharn nela. Dos que nasceram aqui, sou o mais velho que resta." | "Conte sobre a Noite das Cinzas." (`tobias-noite`), "Até logo." (`fechar`) |
| `tobias-noite` | "Em Tharn se conta assim: o céu do norte ficou vermelho, para os lados da capital. Depois veio a cinza, fina como farinha, por três dias. Os guardas da torre nas colinas acenderam o alarme, e ninguém respondeu." | "E o rei?" (`tobias-rei`), "E a vila, depois?" (`tobias-vila`), "Voltar." (`tobias-inicio`), "Até logo." (`fechar`) |
| `tobias-rei` | "Ninguém sabe. Uns dizem que morreu no trono, outros que fugiu. A coroa sumiu com ele. Quem diz que sabe mais está querendo vender alguma coisa." | "Voltar." (`tobias-noite`), "Até logo." (`fechar`) |
| `tobias-vila` | "As granjas queimaram, e ninguém voltou a elas. Quem tinha para onde ir, foi para o sul. A minha família ficou: os antigos diziam que terra largada não espera ninguém. Depois, a vila foi esvaziando aos poucos, geração após geração. Nasci quando ainda havia fumaça em algumas chaminés, e fiquei até a Regência chegar. Tudo o que sei daquela noite, ouvi deles." | "Voltar." (`tobias-noite`), "Até logo." (`fechar`) |

Motivo: conta a Noite das Cinzas (região, seção 3); planta a torre de vigia e o alarme (ato 2) e as Granjas Queimadas sem antecipar as marcas, o culto nem os mortos; sobre o rei fica só o que a premissa já diz (sumiu). As missões secundárias do Tobias vêm em tarefa própria.

## Idade do Velho Tobias (resolvida)

**Decidido em 2026-12-02 (#133):** a queda foi há duzentos anos e Tobias nasceu depois dela; ele guarda as histórias da família. **Ajuste feito na #161:** o nó `tobias-inicio` diz que ele é o mais velho dos nascidos em Tharn, e o `tobias-vila` não diz mais que ele saiu da vila depois da queda: a família dele ficou, e ele ouviu deles o que sabe daquela noite. As missões secundárias dele e a conclusão da `o-meio-nome` foram ajustadas na mesma issue (ver `docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md` e `docs/design/2026-12-02-valores-provisorios-missoes-ato-2.md`). A leitura adotada é "a família ficou"; para usar "a família voltou", basta editar o `tobias-vila` em `data/dialogs.json`. Texto anterior da pendência: o documento do mundo punha a Noite das Cinzas há duzentos anos, e o da região dizia que Tobias "nasceu em Tharn antes da queda"; a primeira versão destes textos evitava fixar a idade dele.

## Fora desta tarefa

- Missões dos NPCs novos (8.4 e 8.5), poções, comércio e conserto.
- Arte própria de cada NPC e a disposição final da Vila (8.1e).
