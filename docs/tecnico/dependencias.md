# Dependências de código de terceiros

Registro das bibliotecas e pacotes de terceiros usados no código: NuGet, complementos do Godot e qualquer outro gerenciador. A arte e o áudio têm registro próprio, em `docs/arte/licencas.md`.

## Regra (decidida em 2026-12-01)

- **Toda dependência nova entra aqui antes de entrar no código**, com versão exata, licença e onde foi conferida. Quem registra é o Lucas, ou uma sessão normal a pedido dele, **fora da esteira**: a esteira não consegue conferir licença, porque não lê fora do repositório nem acessa a rede.
- **Licenças aceitas:** MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, Zlib, ISC, MS-PL e PostgreSQL. As demais precisam de decisão do Lucas, e GPL, AGPL e LGPL ficam de fora.
- **Na esteira:**
  - Na issue, quem cria cita a dependência nova e diz se ela já está aqui.
  - O especialista confere este registro. Se a dependência do plano não estiver aqui, na versão do plano ou numa faixa que a cubra, isso vira pendência do Lucas e a missão para antes de implementar.
  - O executor usa só a versão registrada.
  - A segurança reprova dependência que não esteja aqui.
- Uma versão nova de uma dependência já registrada também precisa de registro, porque a licença pode mudar entre versões.

## Registro

| Pacote | Versão | Onde é usado | Licença | Conferida em | Como foi conferida |
| --- | --- | --- | --- | --- | --- |
| MemoryPack | 1.22.0 | `src/Valdren.Shared` | MIT | 2026-12-01 | nuspec do NuGet (`license type="expression"`) e `LICENSE` de github.com/Cysharp/MemoryPack |
| MemoryPack.Core | 1.22.0 | dependência do MemoryPack | MIT | 2026-12-01 | nuspec do NuGet |
| MemoryPack.Generator | 1.22.0 | dependência do MemoryPack (gerador de código) | MIT | 2026-12-01 | nuspec do NuGet |
| Microsoft.NET.Test.Sdk | 17.14.1 | `tests/Valdren.Tests` | MIT | 2026-12-01 | nuspec do NuGet |
| xunit | 2.9.3 | `tests/Valdren.Tests` | Apache-2.0 | 2026-12-01 | nuspec do NuGet |
| xunit.runner.visualstudio | 3.1.4 | `tests/Valdren.Tests` | Apache-2.0 | 2026-12-01 | nuspec do NuGet |
| Godot.NET.Sdk | 4.7.2 | `client/` (SDK do Godot com C#) | MIT | 2026-12-01 | nuspec do NuGet |
| Konscious.Security.Cryptography.Argon2 | 1.3.1 | `src/Valdren.Server` (senha com Argon2id) | MIT | 2026-12-01 | nuspec do NuGet |
| Testcontainers.PostgreSql | 4.17.0 | `tests/Valdren.Tests` (PostgreSQL real em container nos testes) | MIT | 2026-12-01 | nuspec do NuGet |
| Imagem Docker `postgres:17-alpine` | 17 | `docker-compose.yml` e testes (Testcontainers) | PostgreSQL | 2026-12-01 | licença do PostgreSQL (postgresql.org/about/licence) |
| Microsoft.EntityFrameworkCore | 11.0.0 | `src/Valdren.Server` (banco) | MIT | 2026-12-03 | nuspec do NuGet |
| Microsoft.EntityFrameworkCore.Design | 11.0.0 | `src/Valdren.Server` (migrações; `PrivateAssets=all`) | MIT | 2026-12-03 | nuspec do NuGet |
| Npgsql.EntityFrameworkCore.PostgreSQL | 11.0.0 | `src/Valdren.Server` (provedor PostgreSQL) | PostgreSQL | 2026-12-03 | nuspec do NuGet |
| dotnet-ef (ferramenta local) | 11.0.0 | `.config/dotnet-tools.json` | MIT | 2026-12-03 | nuspec do NuGet |
| Avalonia | 11.3.23 | `src/Valdren.Launcher` (launcher, #159) | MIT | 2026-12-03 | nuspec do NuGet |
| Avalonia.Desktop | 11.3.23 | `src/Valdren.Launcher` (launcher, #159) | MIT | 2026-12-03 | nuspec do NuGet |
| Avalonia.Themes.Fluent | 11.3.23 | `src/Valdren.Launcher` (launcher, #159) | MIT | 2026-12-03 | nuspec do NuGet |
| Velopack | 1.2.161 | `src/Valdren.Launcher` (atualização do launcher, #162) | MIT | 2026-12-03 | nuspec do NuGet; em `net11.0` não traz dependência transitiva |
| vpk (ferramenta) | 1.2.161 | empacotar e publicar o launcher (#162); entra em `.config/dotnet-tools.json` | MIT | 2026-12-03 | nuspec do NuGet |

### Já vem no framework (sem pacote nem registro)

APIs que fazem parte do framework alvo e não precisam de `PackageReference`. A esteira consulta esta lista antes de tratar algo como dependência. Quem confirma e acrescenta é o Lucas, ou uma sessão normal, fora da esteira, olhando o pacote de referência do SDK (`dotnet/packs/Microsoft.NETCore.App.Ref/<versão>/ref/<tfm>/`).

| API | `net11.0` (servidor, testes, launcher) | `net8.0` (Shared, cliente) | Conferido em |
| --- | --- | --- | --- |
| `System.IO.Pipelines` | sim | **não** (seria pacote) | 2026-12-03, no `Microsoft.NETCore.App.Ref` 11.0.0 (antes, 10.0.15 em 2026-12-01) e 8.0.34 |
| `System.Text.Json` | sim | sim | 2026-12-03, no `Microsoft.NETCore.App.Ref` 11.0.0 e 8.0.34 |
| `System.Net.Http` (`HttpClient`) | sim | — | 2026-12-03, no `Microsoft.NETCore.App.Ref` 11.0.0 |
| `System.Net.Sockets` (`TcpClient`) | sim | — | 2026-12-03, no `Microsoft.NETCore.App.Ref` 11.0.0 |
| `System.Diagnostics.Process` | sim | — | 2026-12-03, no `Microsoft.NETCore.App.Ref` 11.0.0 |

### Dependências transitivas conferidas

Pacotes que entram junto com os de cima, resolvidos por `dotnet restore` de um projeto de teste com as versões registradas, em 2026-12-01. As transitivas do EF Core e do Npgsql 10 desta lista (Npgsql 10.0.4, EF Core 10.0.15 e Microsoft.Extensions.* 10.0.15, entre outras) foram substituídas pelas da linha 11, listadas mais abaixo; as do Argon2 e do Testcontainers continuam valendo. Todos com licença aceita: **PostgreSQL** (Npgsql 10.0.4) e **MIT** (os demais): BouncyCastle.Cryptography 2.7.0; Docker.DotNet.Enhanced 4.3.3 e seus pacotes Handler.Abstractions, LegacyHttp, NativeHttp, NPipe, Unix e X509; Humanizer.Core 2.14.1; Konscious.Security.Cryptography.Blake2 1.1.1; Microsoft.Build.Framework 18.0.2; Microsoft.CodeAnalysis.* 5.0.0 e Analyzers 3.11.0; Microsoft.EntityFrameworkCore.Abstractions, .Analyzers e .Relational 10.0.15; Microsoft.Extensions.* 10.0.15 (Caching, Configuration.Abstractions, DependencyInjection, DependencyModel, Logging, Options, Primitives); Microsoft.VisualStudio.SolutionPersistence 1.0.52; Mono.TextTemplating 3.0.0; Newtonsoft.Json 13.0.4; SharpZipLib 1.4.2; SSH.NET 2026.0.0; System.CodeDom 6.0.0; System.Composition.* 9.0.0; Testcontainers 4.17.0.

**Avalonia 11.3.23** (launcher, #159), resolvidos por `dotnet restore` de um projeto `net10.0` com os três pacotes acima, em 2026-12-03, e reconferidos no restore do `src/Valdren.Launcher` em `net11.0` (#159): mesmos pacotes e versões. Licença lida no nuspec de cada um:

- **MIT:** Avalonia.BuildServices 11.3.2; Avalonia.FreeDesktop, .Native, .Remote.Protocol, .Skia, .Win32 e .X11 11.3.23; HarfBuzzSharp 8.3.1.1 e seus NativeAssets (Linux, macOS, WebAssembly, Win32); MicroCom.Runtime 0.11.0; SkiaSharp 2.88.9 e seus NativeAssets (Linux, macOS, WebAssembly, Win32); Tmds.DBus.Protocol 0.21.3.
- **BSD-3-Clause:** Avalonia.Angle.Windows.Natives 2.1.25547.20250602 (ANGLE; o nuspec aponta o arquivo `LICENSE` do pacote, que é o texto BSD de 3 cláusulas do projeto ANGLE).

Notas:

- O **Avalonia.BuildServices** manda telemetria anônima de compilação (não do app em execução). Para desligar, defina a variável de ambiente `AVALONIA_TELEMETRY_OPTOUT=1` na máquina ou no CI. Não muda nada no launcher distribuído.
- A linha **12.x** do Avalonia já existe (12.2.1 em 2026-12-03). Ficou registrada a 11.3.23 porque é a linha que o plano da #159 prevê, com a API mais conhecida, e continua recebendo correções. Subir para a 12 depois é uma troca de versão que precisa de registro novo.

**EF Core 11.0.0 e Npgsql 11.0.0** (migração para `net11.0`), resolvidos por `dotnet restore` de um projeto `net11.0` com o SDK 11.0.100, em 2026-12-03. Licença lida no nuspec: **PostgreSQL** (Npgsql 11.0.0) e **MIT** (os demais): Humanizer.Core 3.0.10; Microsoft.Build.Framework e Microsoft.NET.StringTools 18.9.6; Microsoft.CodeAnalysis.* 5.9.0 e Analyzers 5.9.0-1.26328.17; Microsoft.EntityFrameworkCore.Abstractions, .Analyzers e .Relational 11.0.0; Microsoft.Extensions.* 11.0.0 (Caching.Memory, DependencyInjection, DependencyModel, Logging); Microsoft.VisualStudio.SolutionPersistence 1.0.52; Mono.TextTemplating 3.0.0; System.CodeDom 6.0.0; System.Composition.* 10.0.1.

**.NET 11 (decidido pelo Lucas em 2026-12-03):** servidor, testes e launcher passam para `net11.0`, a versão mais recente (11.0.0 lançada em 2026-11-10, suporte até 2028-11-14). Por isso o EF Core, o Npgsql e o `dotnet-ef` estão na linha 11 (11.0.0), que exige `net11.0`. A `Valdren.Shared` e o cliente continuam em `net8.0` por causa do Godot. O CI instala o SDK `11.0.x`.

### Próximas dependências previstas no plano técnico

Nenhuma no momento. As do marco 2 (EF Core, Npgsql, Argon2id e Testcontainers) foram registradas acima em 2026-12-01.
