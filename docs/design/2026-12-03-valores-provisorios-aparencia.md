# Valores provisórios da aparência do personagem

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores da issue #155 (aparência no servidor). As **opções** e as **quantidades** são **decididas** (#135, 2026-12-02, `docs/design/2026-11-30-base-do-jogo.md`): gênero (2), tom de pele (4), penteado (6) e cor do cabelo (6), com arte LPC, fixos depois da criação. Os valores `lpc` são os da tabela de `docs/arte/licencas.md` (seção "LPC — camadas de aparência"). Provisórios são só os ids, os nomes exibidos e a aparência padrão. Nenhum é número de balanceamento.

Os valores ficam em `data/appearance.json` (`"provisorio": true`) e nas constantes marcadas `PROVISÓRIO` de `src/Valdren.Shared/Appearance/CharacterLookDefaults.cs`. Como o servidor usa a aparência: `docs/tecnico/personagens.md`; formato do arquivo: `docs/tecnico/formato-de-dados.md`.

## Opções

| Opção | id | Nome exibido | `lpc` |
| --- | --- | --- | --- |
| gênero | `masculino` | Masculino | `male` |
| gênero | `feminino` | Feminino | `female` |
| pele | `pele-clara` | Clara | `light` |
| pele | `pele-oliva` | Oliva | `olive` |
| pele | `pele-morena` | Morena | `taupe` |
| pele | `pele-escura` | Escura | `brown` |
| penteado | `penteado-liso` | Liso curto | `plain` |
| penteado | `penteado-longo` | Longo liso | `long_straight` |
| penteado | `penteado-raspado` | Raspado | `buzzcut` |
| penteado | `penteado-chanel` | Chanel | `bob` |
| penteado | `penteado-cacheado` | Cacheado curto | `curly_short` |
| penteado | `penteado-pajem` | Pajem | `page` |
| cor-do-cabelo | `cabelo-preto` | Preto | `black` |
| cor-do-cabelo | `cabelo-castanho-escuro` | Castanho-escuro | `dark_brown` |
| cor-do-cabelo | `cabelo-castanho` | Castanho | `chestnut` |
| cor-do-cabelo | `cabelo-loiro` | Loiro | `blonde` |
| cor-do-cabelo | `cabelo-ruivo` | Ruivo | `redhead` |
| cor-do-cabelo | `cabelo-grisalho` | Grisalho | `gray` |

Motivos: os ids têm o prefixo da opção para serem únicos na coleção e legíveis no banco; ficam separados dos valores LPC porque estes têm `_` e não seguem a convenção de id. Os nomes são descrições diretas em português, sem nomes próprios do mundo; a própria `docs/arte/licencas.md` deixava os nomes de exibição para depois ("Castanho" para `chestnut` é o exemplo dela).

## Outros valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Aparência padrão (personagens criados antes da #155, id que sumiu de `data/`; desde a #157, também a aparência com que a tela de criação abre) | `masculino`, `pele-clara`, `penteado-liso`, `cabelo-castanho` | `CharacterLookDefaults` e o valor padrão das colunas de `Characters` | Repete o boneco de hoje (corpo `male`, pele `light`, cabelo `plain` de `LpcPieces`); a cor `chestnut` é a mais próxima de um castanho neutro, já que a cor do cabelo padrão atual não está entre as 6 |
| Texto de `InvalidAppearance` | "Aparência inválida." | `RejectReasonTexts` | Mesmo tom de "Classe inválida." |
| Tamanho das colunas de aparência | 64 | `ValdrenDbContext.AppearanceIdMaxLength` | Igual às outras colunas de id |
| Ordem da conferência na criação | nome, classe, aparência, limite, nome em uso | `CharacterService.CreateAsync` | Tudo o que não precisa do banco vem antes |

## Observações para o Lucas

- `docs/design/2026-11-30-base-do-jogo.md`, `docs/design/2026-12-02-valores-provisorios-boneco.md` e `docs/arte/licencas.md` chamam a aparência no servidor de "#156"; a issue é a #155 (a #156 é a tela de seleção). Esses documentos não foram mudados aqui; a referência foi corrigida para #155 na #196.
- As peças de equipamento de `data/items.json` são variantes `male`. Desde a #158, o boneco feminino veste as variantes `female`/`thin` das roupas e do elmo grande (`LpcPieces.VariantFor`, tabela em `docs/design/2026-12-02-valores-provisorios-boneco.md`). Sobra uma limitação: a frente do escudo continua a `fg/male` no corpo feminino e pode desencaixar um pouco.
