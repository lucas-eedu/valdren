# Valores provisórios do login e da criação de conta

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Textos e valores de interface da #153 (tela de login no estilo de painel central com coluna lateral, painel de criação de conta com validação ao vivo e painel de opções). Nenhum é número de balanceamento nem dado lido pelo servidor, por isso nenhum vai para `data/`. Ficam em constantes marcadas `PROVISÓRIO` (`PlayerMessages`, `AccountFormTexts`, `LoginPreferences`) e no `client/Screens/LoginScreen.tscn`. O protocolo e o servidor não mudaram.

## Rótulos

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Rótulos do login | "Usuário", "Senha", "Lembrar usuário", "Entrar" (azul, `PrimaryButton`), "Sair" | `LoginScreen.tscn` | Os da issue |
| Botões laterais | "Criar conta", "Opções", "Sair" | `LoginScreen.tscn` | Os da issue |
| Painel de criação | título "Criar conta" (`TitleLabel`); "Usuário", "Senha", "Confirmar senha" (desde a #240, como placeholder dos campos, sem rótulo acima; dicas em fonte 13, ver `2026-12-04-valores-provisorios-telas-em-960x540.md`), "Criar" (`PrimaryButton`), "Voltar" | `LoginScreen.tscn` | Issue; "Criar" azul como já previsto na #152 |
| Painel de opções | título "Opções"; "Servidor", "Porta", "Voltar" | `LoginScreen.tscn` | Servidor e porta saem do login; volume e tela cheia ainda não existem no cliente |

## Dicas ao vivo da criação de conta

Os números vêm sempre de `AccountRules` (hoje: usuário de 3 a 20, senha de 8 a 128).

| Situação | Texto | Onde |
| --- | --- | --- |
| Usuário vazio | "Use de 3 a 20 letras, números ou _." | `AccountFormTexts.UsernameEmpty` |
| Usuário curto | "O usuário precisa ter pelo menos 3 caracteres." | `AccountFormTexts.UsernameTooShort` |
| Usuário longo | "O usuário pode ter no máximo 20 caracteres." | `AccountFormTexts.UsernameTooLong` |
| Usuário com acento, espaço ou outro caractere | "Use só letras sem acento, números e _." | `AccountFormTexts.UsernameInvalidCharacter` |
| Usuário válido | "Usuário válido." | `AccountFormTexts.UsernameValid` |
| Senha vazia | "Use de 8 a 128 caracteres." | `AccountFormTexts.PasswordEmpty` |
| Senha curta | "A senha precisa ter pelo menos 8 caracteres." | `AccountFormTexts.PasswordTooShort` |
| Senha longa | "A senha pode ter no máximo 128 caracteres." | `AccountFormTexts.PasswordTooLong` |
| Senha válida | "Senha válida." | `AccountFormTexts.PasswordValid` |
| Confirmação vazia | "Repita a senha." | `AccountFormTexts.ConfirmationEmpty` |
| Confirmação diferente | "As senhas não conferem." | `AccountFormTexts.ConfirmationMismatch` |
| Confirmação igual | "As senhas conferem." | `AccountFormTexts.ConfirmationValid` |

O caractere inválido é apontado antes do tamanho, para o acento ou o espaço aparecerem logo na digitação. "Senha válida." não estava na lista do plano; foi escolhido para a dica da senha ter confirmação ao vivo como as outras duas.

## Avisos

| Situação | Texto | Onde |
| --- | --- | --- |
| Conectando | "Conectando…" | `PlayerMessages.Connecting` |
| Servidor fora do ar | "Não foi possível conectar ao servidor. Ele pode estar fora do ar. Tente de novo em instantes." | `PlayerMessages.ConnectFailed` (o texto antigo falava em endereço e porta) |
| Versão diferente | "A versão do jogo é diferente da do servidor. Atualize o cliente." (sem mudança) | `RejectReasonTexts.VersionMismatch` |
| Usuário ou senha errados | "Usuário ou senha inválidos." (sem mudança) | `RejectReasonTexts.InvalidCredentials` |
| Conta criada | "Conta criada. Digite a senha para entrar." | `PlayerMessages.AccountCreated` |

## Preferências e layout

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Arquivo de preferências | `user://preferencias.cfg`; seção `login` (chaves `usuario`, `lembrar`) e seção `servidor` (chaves `endereco`, `porta`) | `LoginPreferences` | Pasta de usuário do Godot, fora do repositório; a senha nunca é gravada |
| Padrões de Opções | `127.0.0.1` e `7700` | `LoginPreferences.DefaultHost`, `DefaultPort` | Os de antes no login e no launcher |
| Largura | painel do formulário 360 px; botões da coluna lateral 160 px | `LoginScreen.tscn` | Mantém a largura da #152; 160 px cabe "Criar conta" no tema |
| Espaçamento | 16 px entre o painel e a coluna lateral | `LoginScreen.tscn` | Igual à separação da `EntryColumn` |

## Comportamento

- Criar conta aceito fecha a conexão e volta ao login com o usuário preenchido, a senha vazia e o aviso de conta criada; o foco vai para a senha. Nenhum login é enviado sozinho.
- Falha na criação volta ao painel de criação com o usuário mantido e as senhas apagadas; falha no login apaga a senha.
- Durante "Conectando…", todos os botões ficam desativados e os campos não editáveis.
- Opções só guarda o servidor e a porta ao clicar em Voltar (ou Enter num campo), com a mesma validação de antes; sair de Opções pela coluna lateral descarta a edição.
