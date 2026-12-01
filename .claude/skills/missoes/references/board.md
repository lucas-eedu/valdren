# Mapa do board da esteira

Referência do vigia (`/missoes`) para listar e mover cards no GitHub Project "Valdren". Toda operação de GitHub passa pelo MCP oficial (`mcp__github__*`); nunca `gh` nem navegador. Carregue os schemas com ToolSearch `select:mcp__github__projects_list,mcp__github__projects_write` antes da primeira chamada.

- Owner: `lucas-eedu`; Project: `1`; URL: https://github.com/users/lucas-eedu/projects/1
- Repositório das issues: `lucas-eedu/valdren`
- Labels da esteira: `agente` (issue assumida pela esteira) e `bloqueado` (esteira travada, aguardando o Lucas)

## Campo Status

Campo `PVTSSF_lAHOBHykRM4Bt_RYzhsF7E0` (id numérico `453373005`).

| Coluna | ID da opção | Papel na esteira |
|---|---|---|
| Ideias | `dd8f891a` | ignora; passar de Ideias para A fazer é decisão do Lucas |
| A fazer | `0b4b6a47` | o vigia lista e pega daqui |
| Em andamento | `e693b0ab` | planejar, implementar, portões locais |
| Em revisão | `65d832db` | PR aberto, revisão registrada, CI |
| Testes | `c8eae3d3` | testador no head do PR |
| Concluído | `6104bd25` | PR mesclado em `develop`, issue fechada |

## Campo Tamanho

Campo `PVTSSF_lAHOBHykRM4Bt_RYzhsF8zg`: P `27ca515c`, M `00959b1b`, G `df4e8877`. Preenchido pelo vigia com o `Tamanho:` do plano.

## Transições permitidas pela esteira

Só para a frente: **A fazer → Em andamento → Em revisão → Testes → Concluído**.

- Nunca move para Ideias nem para A fazer.
- Correção depois de CI vermelho ou teste reprovado não volta o card: ele fica na coluna em que está até o próximo avanço.
- Bloqueio não move o card: ele fica onde parou, com a label `bloqueado`.
- Card que já está à frente do destino não é movido (por exemplo, retomada com o card em Testes).

## Como mover um card ou preencher o Tamanho

`mcp__github__projects_write`, método `update_project_item`:

```json
{
  "method": "update_project_item",
  "owner": "lucas-eedu",
  "project_number": 1,
  "item_owner": "lucas-eedu",
  "item_repo": "valdren",
  "issue_number": <número>,
  "updated_field": { "name": "Status", "value": "<nome da coluna>" }
}
```

Para o Tamanho: `"updated_field": { "name": "Tamanho", "value": "P" }` (ou `M`, `G`). Se o schema carregado pedir o campo por id, use o id do campo e o ID da opção das tabelas acima (por exemplo `{ "id": 453373005, "value": "e693b0ab" }` para Em andamento). Confira o schema pelo ToolSearch em vez de adivinhar.

## Como listar

`mcp__github__projects_list`, método `list_project_items`, `owner: lucas-eedu`, `project_number: 1`, `field_names: ["Status", "Tamanho"]`, paginando até `hasNextPage=false` com a mesma query. Duas consultas, cada uma à parte:

```
is:issue is:open status:"A fazer" -label:"tipo:spike" -label:"área:design" -label:"área:arte"
```

```
is:issue is:open label:bloqueado -label:"tipo:spike" -label:"área:design" -label:"área:arte"
```

Confira as labels de cada item na resposta e descarte de novo `tipo:spike`, `área:design` e `área:arte` (o filtro negativo pode falhar com acento). Junte as duas listas sem repetir issue.

## Comentários

Padrão `Missão: <etapa> — <resultado>`, na voz do Lucas, sem citar agente, Claude ou IA, sem caminho local (`/Users/...`, `C:\...`) nem dado sensível. Ao bloquear, o comentário diz o motivo e o que o Lucas precisa fazer para retomar.
