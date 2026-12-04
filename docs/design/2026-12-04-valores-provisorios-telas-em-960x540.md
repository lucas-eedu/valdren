# Valores provisórios das telas em 960×540

Data: 2026-12-04. Issue #240.

Status: **proposta provisória, a revisar pelo Lucas.** Decidido por delegação (2026-12-03), a revisar.

A #220 fixou a resolução base em 960×540 e deixou quatro telas que não cabiam ou se sobrepunham: a janela de equipamento, o painel "Criar conta" do login, a coluna de cartões da seleção e a janela de diálogo com NPC sobre o chat. A #240 ajusta as quatro. São valores de interface, não de balanceamento nem dados lidos pelo servidor; por isso nenhum vai para `data/`. Ficam em constantes marcadas `PROVISÓRIO` e nos `.tscn` do cliente. As medidas na tela estão em `docs/tecnico/2026-12-03-resolucao-e-tela-cheia.md`.

## Valores

| Valor | Escolha | Onde | Motivo |
| --- | --- | --- | --- |
| Equipamento em duas colunas | espaços (nome e espaço de 40 px) à esquerda, título e atributos à direita, separação 12, aviso embaixo na largura toda | `EquipmentWindow.tscn` | Primeira opção da issue; corta a altura de ≈ 700 para ≈ 450 sem rolagem e sem mexer no tamanho dos espaços |
| Rótulos do "Criar conta" | os três rótulos saem; o texto vira placeholder do campo | `LoginScreen.tscn` | Economiza ≈ 81 px, o bastante para caber com folga; o Login e as Opções ficam iguais |
| Fonte das dicas do "Criar conta" | 13 (a mesma das linhas de detalhe dos cartões) | `LoginScreen.tscn` | Mais ≈ 21 px de folga e dica visualmente secundária |
| Cartão da seleção | 300×64 (era 72), margem interna de cima e de baixo 4 (era 6), separação entre cartões 4 (era 8) | `CharacterListScreen.cs` e `.tscn` | Primeira opção da issue (reduzir a altura); as três linhas ainda cabem nos 56 px internos |
| Aviso da seleção | x 24..592 (era x 24..936), à esquerda da coluna de cartões | `CharacterListScreen.tscn` | A coluna fica livre até a borda de baixo, sem depender de quantas linhas o texto de limite tem; os botões de baixo já ficam fora da coluna |
| Posição do diálogo | preso ao canto inferior esquerdo, x 396..784, base em y 410, cresce para cima | `ActionBarLayout.DialogLeft`, `DialogWidth`, `DialogWindow.Place` | Entre o chat (x ≤ 388) e o minimapa (x ≥ 792), sem mudar a altura da base; "mais acima" e centrado não cabe, porque acima do chat (y < 236) sobram só ≈ 150 px abaixo do quadro do alvo |
| Largura do diálogo | 388 (era 480); texto 368 (era 460) | `DialogWindow.tscn` | É o espaço livre entre o chat e o minimapa com folga de 8 de cada lado |

## Observações

- O diálogo continua cobrindo a área dos avisos curtos (x 400..712, y 360..406), como já cobria na posição antiga (x 240..720); a dica "F — Falar" some com o diálogo aberto.
- As alturas são estimadas pelo tema (`client/Interface/ValdrenTheme.tres`); a conferência na tela fica com o Lucas (passo 5 da "Conferência manual" em `docs/tecnico/2026-12-03-resolucao-e-tela-cheia.md`).
