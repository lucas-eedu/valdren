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

### Já vem no framework (sem pacote nem registro)

APIs que fazem parte do framework alvo e não precisam de `PackageReference`. A esteira consulta esta lista antes de tratar algo como dependência. Quem confirma e acrescenta é o Lucas, ou uma sessão normal, fora da esteira, olhando o pacote de referência do SDK (`dotnet/packs/Microsoft.NETCore.App.Ref/<versão>/ref/<tfm>/`).

| API | `net10.0` (servidor, testes) | `net8.0` (Shared, cliente) | Conferido em |
| --- | --- | --- | --- |
| `System.IO.Pipelines` | sim | **não** (seria pacote) | 2026-12-01, no `Microsoft.NETCore.App.Ref` 10.0.15 e 8.0.34 |
| `System.Text.Json` | sim | sim | 2026-12-01, no `Microsoft.NETCore.App.Ref` 10.0.15 e 8.0.34 |

### Próximas dependências previstas no plano técnico

Ainda sem registro. Precisam entrar na tabela acima antes da issue que as usa ir para A fazer:

| Pacote | Issue que vai usar | Licença esperada |
| --- | --- | --- |
| Npgsql.EntityFrameworkCore.PostgreSQL e Microsoft.EntityFrameworkCore | marco 2 (banco) | PostgreSQL e MIT, a conferir |
| Konscious.Security.Cryptography.Argon2 (ou outra para Argon2id) | marco 2 (contas) | MIT, a conferir |
