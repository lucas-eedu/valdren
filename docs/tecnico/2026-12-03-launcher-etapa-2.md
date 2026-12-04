# Launcher, etapa 2 (#162)

Etapa 2 do launcher (decisão 4 do plano técnico, revista na #136): o launcher passa a se atualizar sozinho com o **Velopack** e a atualizar o cliente Godot por um **manifesto de arquivos com SHA-256**, separado do pacote do Velopack. A etapa 1 está em `docs/tecnico/2026-12-03-launcher-etapa-1.md`.

Esta issue faz só o código. O workflow de publicação no CI, a exportação do cliente Godot e os segredos ficam na #195, fora da esteira.

## Decisões

Decisões do Lucas registradas no comentário da #162, em 2026-12-03.

1. **Decidido:** pacote `Velopack` e ferramenta `vpk` na versão **1.2.161** (licença MIT), registrados em `docs/tecnico/dependencias.md`. Em `net11.0` o Velopack não traz dependência transitiva. Só o `src/Valdren.Launcher` referencia o Velopack; o `Valdren.Launcher.Core` e o `tools/Valdren.Publish` seguem sem pacotes.
2. **Decidido:** hospedagem no **GitHub Releases de um repositório público pequeno**, só de distribuição, agora; migrar para a VPS depois. As URLs ficam em `launcher-config.json`, então a mudança não mexe no código.
3. **Decidido:** publicação dividida. O código fica nesta issue; o workflow de CI, a exportação do cliente e os segredos ficam na **#195**.
4. **Decidido:** gatilho de versão por **tag em `main`** (o workflow é da #195).
5. **Decidido:** autenticidade do manifesto só por **HTTPS** nos testes fechados. O formato já prevê o campo `assinatura`, que nesta etapa é lido e ignorado. A assinatura do manifesto fica prevista para **antes do lançamento público**.
6. **Decidido:** o cliente é atualizado por **manifesto**, separado do pacote Velopack do launcher.

## Arquivos

| Arquivo | O que faz |
| --- | --- |
| `src/Valdren.Launcher.Core/Update/ClientManifest.cs` | Modelo e leitura/validação do manifesto. |
| `src/Valdren.Launcher.Core/Update/ManifestBuilder.cs` | Gera o manifesto de uma pasta e prepara a pasta do cliente para publicar. |
| `src/Valdren.Launcher.Core/Update/UpdatePlanner.cs` | Compara o manifesto remoto com a pasta do jogo: o que baixar e o que apagar. |
| `src/Valdren.Launcher.Core/Update/ClientUpdater.cs` | Baixa, confere e troca os arquivos do cliente; desfaz tudo em caso de falha. |
| `src/Valdren.Launcher.Core/Update/UpdateProgress.cs` | Progresso (fase, bytes, arquivo atual) e os textos de status. |
| `src/Valdren.Launcher.Core/Update/UpdateResult.cs` | Resultado: atualizado, já em dia, desligado ou falhou (cliente anterior mantido). |
| `src/Valdren.Launcher/LauncherSelfUpdate.cs` | Atualização do próprio launcher com o `UpdateManager` do Velopack. |
| `tools/Valdren.Publish` | Console que grava `valdren-versao.json` e `manifesto.json` na pasta do cliente exportado. |
| `.config/dotnet-tools.json` | Ferramenta local `vpk` 1.2.161, usada pelo workflow da #195. |

## Formato do manifesto

`manifesto.json`, na base de `atualizacaoUrl`:

```json
{
  "formato": 1,
  "versao": "0.2.0",
  "protocolo": 21,
  "assinatura": "opcional, reservado",
  "arquivos": [
    { "caminho": "Valdren.exe", "tamanho": 123456, "sha256": "64 caracteres hex minúsculos" },
    { "caminho": "Valdren.pck", "tamanho": 9876543, "sha256": "…" },
    { "caminho": "valdren-versao.json", "tamanho": 17, "sha256": "…" }
  ]
}
```

- `formato` precisa ser 1. `versao` é texto livre não vazio; `protocolo` é inteiro maior que 0.
- `caminho` é relativo à pasta do jogo e usa só `/`. O manifesto inteiro é **recusado** se algum caminho for vazio, absoluto, tiver `..`, `.`, `\`, `:`, segmento vazio, for repetido (sem diferenciar maiúsculas), for ao mesmo tempo arquivo e pasta de outro (`a` e `a/b`), ou apontar para a pasta de preparo ou o manifesto local.
- `tamanho` não pode ser negativo; `sha256` tem 64 caracteres hexadecimais minúsculos.
- `assinatura` é opcional (texto). Nesta etapa é lido e ignorado.

## Atualização do launcher (Velopack)

1. `Program.Main` chama `VelopackApp.Build().Run()` antes do Avalonia (trata os ganchos de instalação, atualização e desinstalação).
2. Ao abrir a janela, o `LauncherSelfUpdate` só age se `launcherAtualizacaoUrl` for `https://` **e** o app tiver sido instalado pelo Velopack (`UpdateManager.IsInstalled`). Com `dotnet run` ou URL vazia, não faz nada.
3. URL de `github.com` usa o `GithubSource` (Releases do repositório, sem token, sem pré-lançamentos); outra URL `https://` usa o `SimpleWebSource` (o feed publicado pelo `vpk` numa pasta servida por HTTPS, como a VPS no futuro).
4. Com versão nova: mostra "Atualizando o launcher…", baixa e chama `ApplyUpdatesAndRestart`. Qualquer falha vira o aviso "Não foi possível atualizar o launcher" e a janela segue normal.

## Atualização do cliente (manifesto)

Roda fora da thread da interface, ao abrir a janela, só se `atualizacaoUrl` for `https://`. Durante a atualização, a barra de progresso e o status de arquivos aparecem e o Jogar fica desativado com "Atualizando…" (`PlayGate`). No fim, os dois somem e o painel do servidor mostra "Jogo atualizado" ou "Atualização falhou; jogando a versão instalada" (o motivo aparece na dica do texto).

1. **Recuperação:** se uma atualização anterior foi interrompida no meio da troca (processo encerrado), os arquivos guardados em `.valdren-update/copia/` voltam para o lugar; depois a pasta de preparo é apagada.
2. **Manifesto:** baixa `manifesto.json` (até 8 MiB) e valida. Manifesto recusado encerra a atualização sem mexer em nada.
3. **Plano:** cada arquivo do manifesto é baixado se falta na pasta do jogo ou se o tamanho ou o SHA-256 diferem. Arquivos fora do manifesto remoto só são apagados se estavam no **manifesto local** (`valdren-manifesto-local.json`), isto é, se foram instalados pelo launcher; o que o jogador pôs na pasta (capturas, por exemplo) nunca é apagado. Nada mudou: não baixa nada.
4. **Download:** cada arquivo vai para `.valdren-update/arquivos/`, só por `https://` e no mesmo host da base. Arquivo declarado acima de `tamanhoMaximoArquivoMb` é recusado antes de baixar. A resposta é recusada na hora se o `Content-Length` ou os bytes recebidos passarem do tamanho declarado no manifesto. O tempo limite (`tempoLimiteDownloadMs`) conta o tempo sem receber dados. Queda de rede, erro HTTP, tempo esgotado ou resposta curta tentam de novo até `tentativasDownload` vezes; hash errado e download maior que o declarado não tentam de novo.
5. **Conferência:** o SHA-256 de cada arquivo é calculado durante o download e comparado com o manifesto. Diferente: a atualização para e a pasta do jogo fica como estava.
6. **Troca:** só depois de tudo baixado e conferido. Cada arquivo substituído ou apagado vai antes para `.valdren-update/copia/`; o novo entra por `File.Move` (mesmo disco). O manifesto local é gravado por último, com gravação atômica.
7. **Falha na troca** (arquivo em uso, disco cheio, sem permissão): desfaz na ordem inversa (apaga os novos e devolve as cópias). Em qualquer caso a pasta de preparo é apagada no fim.

Falha ou cancelamento em qualquer passo deixa o cliente anterior funcionando, e o Jogar volta a seguir as regras da etapa 1 com a versão instalada (`valdren-versao.json` da pasta do jogo).

**Pasta padrão do jogo: decidido** pelo Lucas em 2026-12-03 (#199). Sem pasta escolhida em Opções, a pasta do jogo é `<LocalApplicationData>/Valdren/jogo` (`Environment.SpecialFolder.LocalApplicationData`), fora da pasta do launcher, que o Velopack troca a cada atualização:

- Windows: `%LOCALAPPDATA%\Valdren\jogo`;
- macOS: `~/Library/Application Support/Valdren/jogo`.

A pasta é criada pelo `ClientUpdater` antes da atualização, se ainda não existir. As configurações continuam em `<ApplicationData>/Valdren`. Se o sistema não tiver a pasta especial, a atualização do cliente fica desligada e o Jogar pede "Escolha a pasta do jogo em Opções". Antes da #199, o padrão era a pasta do próprio launcher (regra da etapa 1).

## Gerar o manifesto (`Valdren.Publish`)

```
dotnet run --project tools/Valdren.Publish -- manifesto <pastaDoCliente> <versao> <protocolo>
```

Grava, na pasta do cliente exportado, primeiro o `valdren-versao.json` (`{"protocolo": N}`, lido pelo `ClientLocator`) e depois o `manifesto.json`, que já lista o `valdren-versao.json`. Ignora o próprio `manifesto.json`, o manifesto local e a pasta `.valdren-update/`. A ordem dos arquivos é estável (por caminho). Argumentos inválidos (pasta inexistente, versão vazia, protocolo que não é inteiro maior que 0) mostram a mensagem em português e saem com código diferente de 0.

Depois, sobe a pasta inteira (com o `manifesto.json`) para a base de `atualizacaoUrl`.

## Publicação (#195)

Feita em 2026-12-03, fora da esteira.

- **Repositório de distribuição:** `lucas-eedu/valdren-dist`, público, só com o README. Cada versão é uma release com o launcher (Velopack) e o cliente juntos.
- **Segredo:** `DIST_TOKEN` no repositório `valdren`, um token fine-grained com só Contents (leitura e escrita) no `valdren-dist`. Nada fica no repositório.
- **Exportação:** `client/export_presets.cfg` tem os presets "Windows Desktop" (x86_64) e "macOS" (universal), com `dotnet/embed_build_outputs` e `binary_format/embed_pck`. Assim o cliente sai num arquivo só (`Valdren.exe`, cerca de 190 MB), sem subpastas. Isso permite que o manifesto aponte para arquivos soltos de uma release. O Godot exige `client/Valdren.Client.sln` para compilar o C# na exportação.
- **Workflow:** `.github/workflows/publicar.yml`, disparado por tag `v<maior>.<menor>.<correção>` num commit que já está em `main`. No runner Windows, ele:
  1. baixa o Godot 4.7.2 .NET e os templates e confere o SHA-512;
  2. exporta o cliente e gera o manifesto, com o protocolo lido de `Protocol.cs`;
  3. publica o launcher `win-x64` self-contained, preenche as URLs na cópia publicada e empacota com `vpk pack`;
  4. sobe tudo como rascunho (`vpk upload github` e `gh release upload`) e só no fim marca a release como a mais recente.
- **URLs na versão publicada:**
  - `atualizacaoUrl = https://github.com/lucas-eedu/valdren-dist/releases/latest/download/`: o manifesto e o `Valdren.exe` saem da release mais recente;
  - `launcherAtualizacaoUrl = https://github.com/lucas-eedu/valdren-dist`, que vira `GithubSource`.

  No repositório, as duas continuam vazias.
- **Instalador para o jogador:** `Valdren.Launcher-win-Setup.exe`, na página de releases do `valdren-dist`.
- **Fica para depois:** a publicação para macOS, que precisa de runner macOS para o `vpk` e de assinatura e notarização da Apple.

## Configurações novas

Em `launcher-config.json` (valores provisórios em `docs/design/2026-12-03-valores-provisorios-launcher.md`):

| Campo | Padrão | Valor inválido |
| --- | --- | --- |
| `atualizacaoUrl` | vazia | vazia ou não `https://` desliga a atualização do cliente |
| `launcherAtualizacaoUrl` | vazia | vazia ou não `https://` desliga a atualização do launcher |
| `tempoLimiteDownloadMs` | 30 000 | menor que 1 volta ao padrão |
| `tamanhoMaximoArquivoMb` | 512 | menor que 1 volta ao padrão |
| `tentativasDownload` | 3 | menor que 1 volta ao padrão |
