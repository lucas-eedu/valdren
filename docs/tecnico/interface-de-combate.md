# Interface de combate no cliente

Tarefa 3.6 (#56). Fecha o marco 3 no cliente: escolha de alvo, HUD com vida, mana e experiência, quadro do alvo, números de dano, animações simples no boneco provisório e tela de morte com o renascimento. **Sem mudança de protocolo nem de servidor**: o cliente usa só as mensagens que já existiam (`SelectTarget`, `ClearTarget`, `RespawnRequest`, `EntitySpawned` com `Kind` e `Level`, `EntityDamaged`, `EntityDied`, `EntityLevelUp`, `ExperienceGained`, `ExperienceLost`, `PlayerStatus`, `ZoneChange` e `EntityDespawned`). Combate por alvo selecionado é **decidido** (`docs/design/2026-11-30-base-do-jogo.md`); os valores de interface e os textos são **provisórios** (`docs/design/2026-12-02-valores-provisorios-interface-de-combate.md`).

## Onde está o código

Lógica testável, em `Valdren.Shared` (com testes em `tests/Valdren.Tests`):

- `Combat/TabTargeting.cs`: ordem do Tab (`TabTargetingTests`).
- `World/EntityPicking.cs`: entidade sob o clique e pixel para tile (`EntityPickingTests`).
- `Progression/HudFractions.cs`: frações das barras (`HudFractionsTests`).
- `Data/GameData.cs`: `TryGetMonsterByName`, para achar o id do monstro (e a cor) pelo nome do `EntitySpawned` (`GameDataContentTests`).

Cliente (Godot, conferido à mão):

- `client/Main.cs`: entrada (clique, Tab, Esc), mensagens novas e o alvo local.
- `client/EntityAvatar.cs` (nome novo do boneco provisório desde a tarefa 5.3): rótulo com nível, marcador de alvo, passo e esmaecer; nos monstros e NPCs, o círculo com cor por tipo, o piscar e o avanço; nos jogadores, o boneco em camadas (`client/LayeredCharacter.cs`, ver `docs/tecnico/boneco-em-camadas.md`).
- `client/CombatHud.cs`: nível e barra de experiência do jogador, quadro do alvo e aviso de subida de nível (camada 4). Desde a #233, a vida e a mana ficam no `client/ActionBarHud.cs`, acima da barra de ação (ver `docs/tecnico/barra-de-acao.md`).
- `client/DeathScreen.cs`: tela de morte (camada 8).
- `client/FloatingNumber.cs`: número de dano.
- `client/ProjectileEffect.cs`: golpe que viaja do atacante ao alvo, desenhado em código (desde a #229).
- `client/PlayerMessages.cs`: textos.

Camadas presas à janela: HUD 4, minimapa 5, janelas de inventário e equipamento 6 (desde a tarefa 5.4, ver `docs/tecnico/telas-de-itens.md`), tela de morte 8, tela de carregamento 10.

## Escolha de alvo

- **Clique esquerdo** em jogo: o ponto vem de `GetGlobalMousePosition()` do nó `World`, que já aplica a câmera (tarefa 1.5). O `Main` (um `Control` de tela cheia) tem `MouseFilter = Ignore` e o clique é tratado em `_UnhandledInput`; os controles do HUD também ignoram o mouse. `EntityPicking.PickAt` escolhe a entidade cujo centro desenhado está a no máximo meio tile do ponto em X e em Y (com várias, a mais próxima; empate, o menor id). Vale para monstro, jogador ou NPC, menos o próprio boneco. Escolhida, o cliente marca o alvo e envia `SelectTarget`. Clique no chão vazio faz o personagem caminhar sozinho até o tile, desde a #228 (ver `docs/tecnico/caminhada-automatica.md`). Em build de depuração, o tile do clique vai para o log.
- **Tab** (tecla física, sem eco): `TabTargeting.Next` com os monstros vivos conhecidos (vida > 0) e o tile do próprio boneco. Descarta quem está além do alcance (12 tiles, Chebyshev), ordena por Chebyshev, depois pela distância euclidiana e pelo id, e devolve o seguinte ao alvo atual, em ciclo; sem alvo atual na lista, o mais próximo. A lista é refeita a cada Tab, com as posições do momento.
- **Esc**: limpa o alvo local e envia `ClearTarget`. Desde a tarefa 5.4, se houver janela de inventário ou de equipamento aberta, Esc só fecha as janelas; o alvo é limpo no Esc seguinte, sem janela aberta.
- Nada disso envia com o jogador morto, com a tela de carregamento visível, fora do jogo ou com um campo de texto em foco.
- O alvo local é limpo quando a entidade sai da vista (`EntityDespawned`), quando o monstro chega a vida 0, quando o jogador alvo morre, na morte do próprio jogador e na troca de zona (o servidor já limpa o dele).

## Barras e quadro do alvo

- A cada `PlayerStatus`: vida e mana (`HudFractions.Fraction`, texto `atual / máximo`; desde a #233 saíram do canto inferior esquerdo e ficam acima da barra de ação, a vida sobre o bloco esquerdo e a mana sobre o direito), experiência do nível (`HudFractions.Experience` com a curva de `ClientGameData`) e o nível. No nível 30 a barra fica cheia e o texto é "Experiência máxima". Sem dados do jogo, a barra de experiência fica vazia.
- Quadro do alvo: nome, nível e a vida em milésimos (`HudFractions.FromPermille`) do último `EntityDamaged`; 1000 até o primeiro dano.
- `EntityLevelUp` troca o nível do boneco (e do quadro, se for o alvo); do próprio jogador, mostra o aviso de subida por 3 s.
- Desde a #220, a raiz do `CombatHud` e a da `DeathScreen` usam `SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect)`: com `SetAnchorsPreset` o nó, já na árvore com tamanho 0, continuava com tamanho 0, e o quadro do alvo saía cortado no canto superior esquerdo. Ver [resolução e tela cheia](2026-12-03-resolucao-e-tela-cheia.md).

## Números de dano e animações

- Cada `EntityDamaged` cria um número sobre quem levou o dano (branco; vermelho no próprio jogador), que sobe e some.
- Monstro ou NPC que leva o dano pisca em branco; monstro que ataca faz um avanço curto na direção do alvo e volta. O avanço só desloca o desenho, sem mexer na posição interpolada do passo.
- Jogador (desde a tarefa 5.3): o atacante vira para o alvo e toca a animação de ataque da arma; quem leva o dano clareia por um instante e recua (começo da queda do LPC); a skill (`SkillUsed`) toca a animação de skill da arma. Ver `docs/tecnico/boneco-em-camadas.md`.
- Monstro com vida 0 que sai da vista (`EntityDespawned`) some esmaecendo; é tirado da lista de bonecos na hora. Jogador morto (`EntityDied`) cai (animação de morte) e fica esmaecido (40 %) até sair da vista ou renascer.
- Monstros têm cor sólida por tipo (pelo id achado com `TryGetMonsterByName`) e o rótulo "Nome — Nv. N". NPCs têm cor própria. Monstros e NPCs continuam desenhados em código, sem imagem; o nome e os números de dano dos jogadores ficam acima da cabeça do boneco.
- Desde a tarefa 5.3, a camada dos bonecos (`World/Avatars`) ordena por Y; o número de dano é filho dela com `ZIndex = 10`, que vale antes da ordem por Y, e por isso fica sempre por cima dos bonecos.
- **Golpe que viaja** (desde a #229, quando todas as classes passaram a atacar à distância): junto da animação de ataque, o `Main` cria um `ProjectileEffect` do centro do atacante ao centro do alvo, desenhado em `_Draw` por tipo: corte, arco de 90° com raio 10 px em aço claro (`#e8eef8`); perfuração, traço de 12 px com ponta, palha (`#f0d890`); impacto, anel de raio 6 px, laranja (`#e09050`); magia, orbe de raio 4 px com halo, azul (`#8fb8ff`). Anda em linha reta em `ProjectileRules.TravelMs` (600 px/s, entre 60 e 350 ms), virado para o alvo, e some ao chegar. Fica na camada dos bonecos com `ZIndex = 5`: acima dos bonecos e abaixo do número de dano. Na zona escura, como o número, tem `LightMask = 0` e `SelfModulate` com a compensação de luz da zona. O tipo vem do `ProjectileSelector` (skill anotada no `SkillUsed` ou básico pela arma; monstro perto não tem projétil): regras em `docs/tecnico/combate.md`. O número de dano não espera o projétil. Formas e cores provisórias, a arte final fica para uma issue de arte.
- O próprio jogador não tem mais o contorno amarelo em volta do círculo (o boneco em camadas não tem círculo): é reconhecido pelo nome em amarelo, pela câmera centrada nele e pelo marcador do minimapa.

## Tela de morte

- `EntityDied` do próprio jogador abre a tela; `ExperienceLost` preenche a experiência perdida (chegue antes ou depois).
- O botão "Renascer na Vila de Tharn" envia `RespawnRequest` e fica desabilitado até a tela fechar (um pedido por vez).
- A tela fecha no `ZoneChange` seguinte (a resposta do renascimento). Voltar ao login também a fecha.
- `ExperienceGained` não tem efeito visual próprio: o `PlayerStatus` do mesmo passo atualiza a barra.

## Limitação conhecida

O `EntitySpawned` não traz a vida: uma entidade que entra na vista já ferida aparece com a barra cheia (1000) até o próximo `EntityDamaged`. Aceito nesta tarefa, sem mudar o protocolo.

## O que fica fora

- Barra de skills nas teclas 1–5 (tarefa 4.3).
- Sprites de monstros e NPCs (o boneco em camadas dos jogadores entrou na tarefa 5.3).
- Som e partículas (o golpe que viaja da #229 é desenhado em código, sem partículas nem imagem).
