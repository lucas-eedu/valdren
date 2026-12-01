# Valdren

MMORPG 2D em pixel art, original, com visão de cima e mundo em tiles.

Referências de sistemas: MU Online, Lineage 2, Perfect World, Karos Online e Ravendawn. Nada desses jogos é copiado (nomes, arte, mapas, itens, textos).

## Fase atual

Concepção: ainda não há código de jogo. A base técnica está começando: a stack e o kanban estão decididos (portões 1 e 2 fechados) e a esteira de agentes (portão 3) está em andamento, ainda como proposta.

## Stack decidida

- Cliente: Godot 4 com C#.
- Servidor: .NET (C#).
- Código compartilhado: biblioteca C# usada pelo cliente e pelo servidor.
- Banco: PostgreSQL.

Launcher em .NET (Avalonia + Velopack): **proposta**.

## Documentos

| Documento | Conteúdo |
| --- | --- |
| [Próximos passos](docs/proximos-passos.md) | Decisões tomadas, portões antes do código, questões em aberto |
| [Design da base](docs/design/2026-11-30-base-do-jogo.md) | Níveis 1–30, classes, equipamento, combate, missões |
| [Como construir](docs/tecnico/2026-11-30-como-construir.md) | Alternativas técnicas e stack escolhida |
| [Kanban](docs/processo/2026-11-30-kanban.md) | Board, colunas, labels e convenções |
| [Esteira de agentes](docs/processo/2026-11-30-esteira-de-agentes.md) | Fluxo dos agentes da issue ao PR (proposta) |
| [Kanban e agentes](docs/pesquisa/2026-11-30-kanban-e-agentes.md) | Pesquisa de ferramentas para o board e a esteira |
