# Valores provisórios do launcher (#159)

Status: **proposta provisória, a revisar pelo Lucas.**

Valores e textos escolhidos para a etapa 1 do launcher. Os números ficam em `src/Valdren.Launcher/launcher-config.json` e as notícias de exemplo em `data/launcher/noticias-padrao.json`, os dois marcados com `"provisorio": true`. Como funciona: `docs/tecnico/2026-12-03-launcher-etapa-1.md`.

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Tamanho da janela | 960×540, escala 1× | Mesmo tamanho de `fundo-entrada.png` (`docs/arte/interface.md`), sem distorcer o pixel art |
| Host e porta padrão | `127.0.0.1` e `7700` | Iguais ao padrão da tela de login e a `ServerOptions.DefaultPort` |
| URL das notícias | vazia | Decisão do Lucas: fica vazia até o repositório público de notícias existir; vazia = cópia salva ou padrão |
| Tempo limite do status | 3 s | Consulta leve; o launcher não trava com o servidor fora |
| Tempo limite das notícias | 5 s | Download pequeno; falha cai na cópia salva |
| Tamanho máximo do JSON de notícias | 1 MiB | Bem acima de 20 notícias de texto; barra um arquivo errado ou grande demais |
| Notícias mostradas | até 20, mais nova primeiro | Quadro legível sem paginação |
| Links | lista vazia | Não há site nem Discord ainda; a área fica escondida |
| Pasta do jogo padrão | a pasta do próprio launcher | Na etapa 1 o launcher vai no mesmo pacote do cliente |
| Textos | "Jogar", "Opções", "Notícias", "Anúncio", "Servidor", "Servidor online", "Servidor offline", "Atualize o cliente", "Escolha a pasta do jogo em Opções", "Consultando o servidor…" | Diretos, no tom sério do mundo |
| Textos de Opções | "Pasta do jogo", "Escolher pasta", "Cancelar", "Salvar" | Diretos, iguais aos botões das telas de entrada |
| Origem das notícias | "online", "cópia salva", "padrão" | Mostra ao jogador se o quadro está atualizado |
| Notícias de exemplo | 2 itens: anúncio "Abertura do teste fechado" (2026-12-20) e notícia "A Vila de Tharn acende as tochas" (2026-12-10) | Mostrar os dois tipos, dentro do mundo decidido (Vila de Tharn, Desbravadores) |
| Versão do launcher | 0.1.0 | Mesma do cliente (`config/version` em `client/project.godot`) |
