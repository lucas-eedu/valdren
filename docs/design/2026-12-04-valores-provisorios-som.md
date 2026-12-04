# Valores provisórios do som (#273)

Status: **proposta provisória, a revisar pelo Lucas.** Decidido por delegação em 2026-12-04. As regras da #273 (canais, ±5 % de tom, no máximo 4 cópias, crossfade de 1,5 s, música de chefe, silenciar fora de foco ligado por padrão) são da issue. Os detalhes abaixo foram escolhidos para fechar a implementação.

Onde ficam: o campo `padrao` em `data/sons.json` (com `"provisorio": true`) e as constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Audio/` e em `client/Audio/AudioDirector.cs`. Como funciona: [`docs/tecnico/som.md`](../tecnico/som.md).

## Mixagem e volumes

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Volumes padrão | Geral 80, Música 60, Efeitos 80, Interface 70 (%) | A música fica abaixo dos efeitos para não cansar no grind e ainda dá margem para subir. |
| Ambiente | No barramento Música, 6 dB abaixo da música | A issue só prevê 4 canais, e o ambiente é fundo, como a música. |
| Conversão do volume | 0 % silencia o barramento; acima disso, `20·log10(p/100)` dB | É a curva padrão de volume. |
| Gravação | `user://preferencias.cfg`, seção `som`, chave `ajustes`, texto `geral,musica,efeitos,interface,silenciar` | Mesmo arquivo e mesmo padrão de `HuntPreferences` e `KeymapPreferences`. |
| Onde ajustar | Só no painel Opções da tela de login | O jogo ainda não tem menu de opções em jogo; isso fica para depois. |
| Textos das Opções | "Volume geral", "Música", "Efeitos", "Interface", "Silenciar com a janela fora de foco" | São os nomes dos canais da issue. |

## Música e ambiente

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Zona sem música própria | Campo `padrao` em `data/sons.json`: `caca-tharn` e `campo` | A issue pede "a da região". Hoje toda zona é dos Campos de Tharn, e a tabela não liga zona a região. |
| Música de chefe | Toca com um monstro `boss: true` vivo (vida acima de 0) a até 12 tiles do jogador; o ambiente continua o da zona | É o mesmo alcance do som posicional e não depende do servidor. |
| Conferência do chefe | A cada 500 ms | É barato e não tem atraso perceptível. |
| Música das telas de entrada | Zona `login` no login, na lista e na criação de personagem | Até entrar no mundo, toca a mesma faixa. |
| Crossfade | Linear, com `crossfadeSegundos` de `data/sons.json` (1,5 s); vale também para o ambiente | É o valor da issue. |

## Efeitos

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Alcance posicional | `MaxDistance` 384 px (12 tiles de 32 px), `Attenuation` 1 | São os "cerca de 12 tiles" da issue. |
| Som do golpe | No dano, pelo tipo do golpe da #229: corte → `golpe-corte`, impacto → `golpe-impacto`, perfuração → `flecha`, magia → `magia-acertar`. O tipo é o escolhido pelo `ProjectileSelector`; sem projétil (monstro perto), vale o golpe básico do atacante. O som sai na posição do atacante, ou sem posição se o atacante é o próprio jogador | Um som por tipo de golpe, como pede a issue. |
| Acertar e levar dano | `acerto-alvo` quando o próprio jogador acerta golpe físico; `dano-levado` quando o próprio jogador leva dano. Os dois sem posição | O retorno do combate fica só para quem joga. |
| Morte | `morte-monstro` no dano que leva um monstro à vida 0, na posição dele; `morte-jogador` no `EntityDied`, sem posição se é o próprio jogador | O cliente já detecta a morte do monstro assim no `ShowDamage`. |
| Skills | No `SkillUsed`, skill com efeito de cura toca `cura`; senão, se o golpe é magia, toca `magia-lancar`. Na posição de quem lançou | Lançar e acertar a magia são dois momentos distintos. |
| Progresso e comércio | `subir-nivel` (do próprio jogador sem posição; de outros, posicional), `loot` e `ouro` (item `ouro`), `missao-aceita`, `missao-concluida`, `troca-concluida` (só troca feita) e `negocio-loja` | Ficam ligados às mensagens que já existem. |
| Passos | `passo` a cada `EntityMoved` do próprio jogador; os passos dos outros não tocam | Um conjunto só, como na issue, sem poluir o som com 60 jogadores. |
| Erro | `erro` no canal Interface para as recusas: `ItemUseRejected`, `SkillLearnRejected`, `SkillRejected`, `DialogRejected`, `QuestRejected`, `GatherRejected`, `EquipmentRejected`, `ChatRejected`, `PartyRejected`, `TradeRejected` e `ShopRejected` | A issue pede som para "erro ou ação recusada". |
| Interface | `interface-clique` em todo botão (`BaseButton.Pressed`); `janela-abrir` e `janela-fechar` nas 8 janelas do jogador (não no diálogo nem nos pedidos de grupo ou de troca) | Clique e janelas, como na issue, sem som a cada fala de NPC. |
| Canal de cada som | Interface: clique, janelas e erro. Efeitos: todo o resto | Separa a interface do jogo. |
| Jogador que já entra morto na vista | O `EntityDied` que o servidor manda junto com a entrada na vista de um jogador já morto (inclusive na entrada no mundo e na troca de zona) não toca `morte-jogador`; só a morte de verdade toca (`SoundSnapshotTracker`) | O corpo que aparece não é uma morte nova. |

## Detalhes de implementação

Também decididos por delegação, a revisar.

| Detalhe | Escolha | Motivo |
| --- | --- | --- |
| Volume 0 e fora de foco | O barramento vai a −80 dB (`SoundSettings.SilentDb`) e também fica mudo | Evita −∞ dB e garante silêncio. |
| Tocadores de efeito | Um tocador novo por som, liberado no fim (`Finished`), sem reaproveitar | É simples, e o limite de 4 cópias já segura a quantidade. |
| Troca interrompida | Uma troca nova no meio de outra parte do volume atual da faixa que estava entrando. A faixa que ainda estava saindo para na hora | Com dois tocadores por faixa, um deles precisa ser liberado para a faixa nova. |
| Som do golpe | Só toca quando o atacante está visível e é diferente do alvo | É o mesmo caso em que o cliente já desenha o ataque e o projétil. |

## Pendências

- **Troca interrompida sem corte:** hoje, quando uma troca começa no meio de outra, a faixa que ainda estava saindo para de uma vez. Isso pode soar como um corte se a troca anterior tiver começado há pouco. Para resolver, seria preciso um terceiro tocador por faixa, só para esse resto sumir aos poucos, e o plano da #273 prevê dois.
