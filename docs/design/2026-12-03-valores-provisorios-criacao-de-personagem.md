# Valores provisórios da criação de personagem

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores da #157 (tela de criação de personagem no estilo da criação do Lineage 2). Os textos curtos das classes são dados do jogo e ficam em `data/classes.json` (campo `description`, num arquivo já marcado `"provisorio": true`). O resto são textos de interface e valores de layout, em constantes marcadas `PROVISÓRIO` (`CharacterCreateScreen`, `ClassOverview`, `CharacterNameFeedback`, `PreviewFacing`, `PlayerMessages`) e em `client/Screens/CharacterCreateScreen.tscn`, como na #152, na #153 e na #156.

## Textos das classes

Em `data/classes.json`, campo `description`. Partem do papel e da arma **decididos** em `docs/design/2026-11-30-base-do-jogo.md`, em tom sério e sem lore nova.

| Classe | Texto curto | Motivo |
| --- | --- | --- |
| DK | "Guerreiro de armadura que segura a linha de frente. Aguenta o golpe que cairia nos companheiros e responde com a espada." | Tanque e dano físico, espada e escudo (papel revisto na #229) |
| Arqueiro | "Atirador paciente que derruba o inimigo antes que ele chegue perto. Frágil de perto, certeiro de longe." | Dano físico à distância, arco |
| Mago | "Estudioso das artes arcanas que queima grupos inteiros de inimigos. Pouca vida, muita mana." | Dano mágico em área, cajado; bate com os atributos provisórios (vida 70, mana 80) |
| Healer | "Mantém o grupo de pé com curas e proteções. No norte sem lei, é quem decide se a expedição volta." | Cura e buffs, cetro e escudo; "norte sem lei" vem da premissa decidida em `2026-12-01-mundo-e-historia.md` |

O campo `description` é opcional no carregador e, se presente, não pode ser vazio. Assim não quebra as fixtures dos testes nem quem monta a classe à mão; os dados reais têm as quatro.

## Valores da tela

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Disposição | classe à esquerda (coluna de 320 px), aparência à direita (280 px), boneco no centro, nome e botões numa barra embaixo, margem de 24 px | `CharacterCreateScreen.tscn` | A referência do Lineage 2 pedida na issue |
| Painel da classe | os cartões de classe em duas colunas no topo; embaixo, papel, texto curto, atributos, arma e skill inicial, com rolagem se não couber | `CharacterCreateScreen.tscn` | Cabe na resolução base (1152×648) sem cortar texto |
| Ícone da classe | o selo de `ClassBadges` da #156 (sigla e cor), no tamanho `CharacterListScreen.BadgeSize` (40×40) | `CharacterCreateScreen` | O kit não tem ícones de classe (`docs/arte/interface.md`). Um selo só nas duas telas |
| Botão de classe | cartão `CharacterCard` de 52 px de altura com o selo e o nome da classe (`CharacterCardLabel`, 16 px) | `CharacterCreateScreen` | A mesma peça dos cartões da seleção; o estado marcado é o `pressed` do cartão |
| Rótulos dos atributos | "Vida", "Mana", "Ataque físico", "Ataque mágico", "Defesa física", "Defesa mágica", "Alcance do ataque" ("1 tile", "N tiles"), "Ataque a cada" ("1,5 s") | `ClassOverview` | Os nomes usados na janela de equipamento e no HUD. O intervalo em segundos com vírgula é mais legível que milissegundos |
| Título dos atributos | "Atributos no nível 1" | `PlayerMessages.ClassStatsTitle` | Deixa claro que são sem equipamento e que crescem |
| Skills iniciais | as skills da classe com `requiredLevel` 1, "Nome: descrição", sob o título "Skill inicial (já vem aprendida, no espaço 1 da barra)" | `ClassOverview`, `PlayerMessages.StartingSkillsTitle` | Quando entrou, o personagem nascia sem skill aprendida e a do nível 1 era a primeira que ele aprendia, com o mestre da Vila. Desde a #230 ele nasce com a skill inicial da classe (`startingSkill`) já aprendida e o Healer mostra duas skills do nível 1 (`docs/tecnico/mestres-e-barra-de-skills.md`); o título passou a dizer que a skill já vem aprendida, no espaço 1 da barra (decidido por delegação, 2026-12-04, a revisar) |
| Rótulo da arma | "Arma: <weapon>" | `PlayerMessages.WeaponLine` | O campo `weapon` decidido |
| Escala do boneco | `CharacterListScreen.PreviewScale` (3) | `CharacterCreateScreen` | A mesma da seleção (#156), sem repetir o número |
| Pés do boneco | (0,5; 0,78) do palco central, arredondado para pixel inteiro | `CharacterCreateScreen.PreviewFeetRatio` | Centro horizontal; o corpo de 192 px cabe acima com folga e os botões de girar ficam abaixo |
| Animação da prévia | andar no lugar | `CharacterCreateScreen` (`SetMoving(true)`) | O LPC não tem "parado animado". O andar mostra o set em movimento, como na criação do Lineage 2 |
| Ordem do giro | "›": baixo → direita → cima → esquerda; "‹": o inverso | `PreviewFacing.Rotate` | Giro contínuo e previsível pelas 4 direções da folha LPC |
| Limite do arrasto | 32 px de tela por passo, arrastando com o botão esquerdo no palco | `CharacterCreateScreen.DragThresholdPixels`, `PreviewFacing.DragSteps` | Um tile. Não gira sem querer num clique |
| Direção ao abrir | para baixo | `CharacterCreateScreen` | De frente para o jogador |
| Aparência ao abrir | `CharacterLookDefaults.Look` (masculino, pele clara, liso curto, castanho) | `CharacterCreateScreen` | O padrão já decidido como provisório na #155 |
| Rótulos da aparência | "Gênero", "Tom de pele", "Penteado", "Cor do cabelo"; setas "‹" e "›"; "Aleatório" | `PlayerMessages` | Os nomes das opções decididas na #135 |
| Rótulos da tela | título "Criar personagem"; "Nome"; "Criar"; "Voltar" | `PlayerMessages` | Os de antes |
| Retorno do nome | vazio: "Use de 3 a 16 letras ou números."; curto: "Nome curto demais: use ao menos 3 caracteres."; longo: "Nome longo demais: use até 16 caracteres."; caractere inválido: "Use só letras sem acento e números, sem espaços."; válido: "Nome disponível para tentar." | `CharacterNameFeedback` | Explica a regra de `CharacterNameRules`. O válido não promete que o nome está livre, porque só o servidor sabe. Desde a #196, os números 3 e 16 vêm de `CharacterNameRules.MinLength` e `MaxLength`, não estão escritos no texto |
| Aviso de aparência inválida | "Aparência inválida: voltou ao padrão. Confira e toque em Criar de novo." no aviso geral, quando Criar encontra uma aparência fora de `data/appearance.json`; a aparência volta ao padrão, o boneco é redesenhado e o pedido não é enviado | `PlayerMessages.AppearanceReset`, `CharacterCreateScreen.SubmitCreate` | Mesmo começo de `RejectReasonTexts.InvalidAppearance` ("Aparência inválida."); diz o que aconteceu e o que fazer (#196). **Provisório** |
| Recusa no campo | `NameInUse` e `InvalidName` (os textos de `RejectReasonTexts`) no lugar do retorno do nome, até o nome mudar; as outras recusas no aviso geral | `client/Main.cs`, `CharacterCreateScreen.ShowNameRejected` | "A recusa de nome em uso mostrada no campo" pedida na issue |
| Classe marcada ao abrir | a primeira de `data/classes.json` (DK) | `CharacterCreateScreen` | Como antes |
