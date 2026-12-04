# Som do cliente (#273)

Como o cliente toca efeitos, música e ambiente. Os arquivos e as licenças estão em [`docs/arte/2026-12-04-sons.md`](../arte/2026-12-04-sons.md); os valores escolhidos por delegação, em [`docs/design/2026-12-04-valores-provisorios-som.md`](../design/2026-12-04-valores-provisorios-som.md). O servidor e o protocolo não mudam: os sons ficam ligados às mensagens que o cliente já recebe.

## Onde fica cada parte

| Parte | Onde |
| --- | --- |
| Tabela de sons | `data/sons.json` (formato em [`formato-de-dados.md`](formato-de-dados.md#datasonsjson)) |
| Regras puras, com testes | `src/Valdren.Shared/Audio/` |
| Aplicação no Godot | `client/Audio/AudioDirector.cs` |
| Ligação aos eventos | `client/Main.cs` (`PlayCues`, `UpdateMusic`, `PlayWindowSound`) |
| Volumes nas Opções | `client/Screens/LoginScreen.cs` e `client/Interface/AudioPreferences.cs` |
| Testes | `tests/Valdren.Tests/Sound*Tests.cs` |

## Barramentos

O `AudioDirector` cria em código, ao iniciar, os barramentos `Musica`, `Efeitos` e `Interface`, todos mandando para o `Master`, que é o canal Geral. Só cria o que ainda não existe, então não há `.tres` de barramentos no projeto. A música e o ambiente tocam no `Musica`; o ambiente fica 6 dB abaixo da música.

## `data/sons.json`

O `AudioDirector` lê o arquivo embutido no assembly (`ZoneResources.ReadText`) e o valida com o `SoundDataParser`. Com erro, avisa no log (`GD.PushError`) e o jogo segue sem som. Os caminhos dos arquivos vêm só dos dados: nenhum caminho de som é fixado no código.

Cada stream é carregado uma vez e guardado num cache.

## Efeitos

- **Variação:** `SoundData.FileFor` sorteia um dos arquivos do evento.
- **Tom:** `SoundPitch.FromUnit` leva um número sorteado de 0 a 1 ao tom de 0,95 a 1,05.
- **Limite:** `SoundVoiceLimiter` deixa no máximo 4 cópias do mesmo evento ao mesmo tempo. A cópia que passa do limite não toca.
- **Posição:** um som de outra entidade toca num `AudioStreamPlayer2D` na posição do boneco, com alcance de 384 px (12 tiles) e atenuação 1. Os sons do próprio jogador e os de interface tocam num `AudioStreamPlayer`, sem posição. Se o boneco de origem não existe, o som posicional não toca.

## Regras de evento para som

`SoundCueRules` devolve a lista de sons (`SoundCue`: evento, canal e entidade de origem) e o `Main` só os toca:

- `ForMessage`: chamada na primeira linha do `HandleMessage`, para toda mensagem do servidor. Cobre missão aceita e concluída, loot e ouro, negócio da loja, troca concluída, subida de nível, morte de jogador, passo do próprio jogador e as recusas, que tocam `erro` no canal Interface.
  - Quando um jogador já morto entra na vista, o servidor manda o `EntitySpawned` dele seguido de um `EntityDied` (`Zone.SendSpawned`). Isso também vale na entrada no mundo e na troca de zona.
  - O `SoundSnapshotTracker` observa as mensagens em ordem e marca esse `EntityDied` como estado inicial. O `ForMessage` recebe essa marca (`fromSnapshot`) e não toca `morte-jogador`.
- `ForDamage`: chamada no `ShowDamage`. O golpe sai pelo tipo do projétil escolhido pelo `ProjectileSelector`, ou pelo golpe básico do atacante quando não há projétil. Também cobre `acerto-alvo`, `dano-levado` e `morte-monstro`.
- `ForSkillUsed`: chamada no `NoteSkillProjectile`. Toca `cura` ou `magia-lancar`.

O clique (`interface-clique`) toca em todo `BaseButton`: o `AudioDirector` percorre a árvore uma vez e depois segue o `SceneTree.NodeAdded`. As janelas do jogador (inventário, equipamento, diário, livro de skills, painel da caça, troca, montagem de loja e loja vista) tocam `janela-abrir` e `janela-fechar` no `VisibilityChanged`, só em jogo e sem a tela de carregamento.

## Música e ambiente

- **Por zona:** `SoundMusicSelector.Choose` devolve a música e o ambiente da zona. Zona fora da tabela usa o `padrao`. As telas de entrada usam a zona `login`.
- **Quando muda:** o `Main` informa a zona ao `AudioDirector` no `ServerWelcome` e no `ZoneChange`, depois do `TryLoad` bem-sucedido, e na volta ao login.
- **Chefe:** a cada 500 ms, o `UpdateMusic` procura um monstro com `"boss": true` (pelo nome, em `GameData.TryGetMonsterByName`) e vida acima de 0 a até 12 tiles do jogador (`SoundMusicSelector.IsBossNearby`). Com chefe perto, toca a `musicaDeChefe`, e o ambiente continua o da zona.
- **Troca suave:** cada faixa (música e ambiente) usa dois `AudioStreamPlayer`. O que sai baixa e o que entra sobe de forma linear (`SoundCrossfade.Gains`) em `crossfadeSegundos` (1,5 s). A mesma faixa não recomeça. Uma troca no meio de outra parte do volume atual da faixa que entrava, e a que ainda saía para na hora (pendência em [`2026-12-04-valores-provisorios-som.md`](../design/2026-12-04-valores-provisorios-som.md#pendências)).

## Loop sem editar `.import`

Os `.ogg` de música e de ambiente foram importados com `loop=false`. O `AudioDirector` liga o loop ao carregar (`AudioStreamOggVorbis.Loop = true`). Nenhum `.import` é editado à mão, como pede o `AGENTS.md`.

## Volumes e preferências

`SoundSettings` guarda os quatro volumes (Geral, Música, Efeitos, Interface, de 0 a 100) e a opção "Silenciar com a janela fora de foco", ligada por padrão.

- **Conversão:** 0 % silencia o barramento; acima disso, o volume vai a `20·log10(p/100)` dB (`SoundSettings.ToDb`).
- **Onde ajustar:** no painel Opções da tela de login, montado em código, sem editar o `.tscn`, com quatro sliders (passo 5) e uma caixa. A mudança vale na hora (`LoginScreen.SoundSettingsChanged`).
- **Gravação:** ao soltar o slider e ao mudar a caixa, em `user://preferencias.cfg`, seção `som`, chave `ajustes`, no texto `geral,musica,efeitos,interface,silenciar` (`AudioPreferences`). As outras seções do arquivo ficam como estão.
- **Fora de foco:** o `AudioDirector` trata `NotificationApplicationFocusOut` e `NotificationApplicationFocusIn` e silencia o `Master` enquanto a janela está fora de foco, se a opção estiver ligada.
