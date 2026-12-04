# Valores provisórios da aparência dos NPCs

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores da issue #221 (NPCs desenhados com o boneco em camadas). A escolha da aparência de cada NPC pelas peças que já estão no catálogo foi delegada ao vigia, por ora. Nenhum é número de balanceamento. Não confundir com `docs/design/2026-12-03-valores-provisorios-aparencia.md`, que é a aparência do jogador.

Os valores ficam em `data/npcs.json` (`"provisorio": true`, campo `appearance` de cada NPC `pessoa`) e, os da placa do quadro de avisos, nas constantes marcadas `PROVISÓRIO` de `client/EntityAvatar.cs`. Trocar a aparência de um NPC é editar só `data/npcs.json`. Formato do campo: `docs/tecnico/formato-de-dados.md`; como o cliente desenha: `docs/tecnico/boneco-em-camadas.md`.

## Critérios

- Gênero pelo nome e pelo título já decididos (Capitã, mestra, Irmã, Irmão, "a ferreira").
- Tons de pele e penteados distribuídos para os NPCs não ficarem iguais.
- O catálogo não tem túnica, avental, martelo nem roupa de tecido: "túnica" e "avental" são aproximados com o torso de couro, a calça e a capa tingidos (o `modulate` multiplica a cor, então só escurece ou tinge).
- Cores reaproveitam a paleta dos sets de `data/items.json` quando servem.
- As peças usam a variante `male`, como os itens; no corpo feminino a montagem troca sozinha pela variante feminina.

## Aparência de cada NPC

| NPC | Look (gênero, pele, penteado, cor) | Peças (`piece` e `modulate`) | Motivo |
| --- | --- | --- | --- |
| Capitã Mareth Ivenn (`mareth-ivenn`) | feminino, pele-morena, penteado-chanel, cabelo-castanho-escuro | `torso/chainmail/male` `#9098a0`; `legs/pantaloons/male` `#5a4a3a`; `feet/boots/basic/male`; `arms/hands/gloves/male` `#5a4a3a`; `cape/solid` `#7a2a2a`; `weapon/sword/arming` | Armadura e espada; cota de malha e capa escura para distinguir de Bram; sem elmo para mostrar o rosto |
| Bram, mestre de armas (`mestre-bram`) | masculino, pele-escura, penteado-raspado, cabelo-preto | `torso/armour/plate/male`, `legs/armour/plate/male`, `feet/armour/plate/male`, `arms/armour/plate/male`, todos `#c8ccd4`; `weapon/sword/arming` `#d0d8e8`; `shield/crusader` `#a07848` | Armadura pesada: as placas do catálogo, com espada e escudo |
| Kaela, mestra do arco (`mestra-kaela`) | feminino, pele-oliva, penteado-longo, cabelo-ruivo | `torso/armour/leather/male` `#6a8a4a`; `legs/pantaloons/male` `#6a8a4a`; `feet/boots/basic/male`; `arms/hands/gloves/male` `#6a8a4a`; `cape/solid` `#5a6a48`; `weapon/ranged/bow/normal` `#806040` | Roupa leve e arco, nos verdes dos sets de arqueiro |
| Velmor, mestre de magia (`mestre-velmor`) | masculino, pele-clara, penteado-longo, cabelo-preto | `torso/armour/leather/male` `#6a6ac0`; `legs/pantaloons/male` `#6a6ac0`; `feet/boots/basic/male`; `cape/solid` `#6a6ac0`; `weapon/magic/simple` | Túnica e cajado, aproximados com couro e capa no azul dos sets de mago |
| Irmã Ilsa (`irma-ilsa`) | feminino, pele-escura, penteado-pajem, cabelo-preto | `torso/armour/leather/male` `#e8e0c0`; `legs/pantaloons/male` `#e8e0c0`; `feet/boots/basic/male`; `cape/solid` `#e8e0c0` | Túnica clara, no creme dos sets de curandeiro |
| Irmão Doran (`irmao-doran`) | masculino, pele-morena, penteado-raspado, cabelo-castanho-escuro | `torso/armour/leather/male` `#d8d0b8`; `legs/pantaloons/male` `#d8d0b8`; `feet/boots/basic/male`; `cape/solid` `#d8d0b8` | Túnica clara, um tom diferente da Ilsa |
| Olna, a ferreira (`olna-ferreira`) | feminino, pele-oliva, penteado-cacheado, cabelo-castanho | `torso/armour/leather/male` `#7a5a3a`; `legs/pantaloons/male` `#8a7a5a`; `feet/boots/basic/male`; `arms/hands/gloves/male` `#5a4a3a` | Avental ou roupa de trabalho: couro escuro e luvas de forja; o catálogo não tem martelo |
| Velho Tobias (`velho-tobias`) | masculino, pele-clara, penteado-liso, cabelo-grisalho | `torso/armour/leather/male` `#a08868`; `legs/pantaloons/male` `#8a7a5a`; `feet/boots/basic/male` | Cabelo grisalho e roupa simples |

O quadro de avisos (`quadro-de-avisos-tharn`) não tem `appearance`: o carregador recusa o campo em NPC `quadro`.

## Placa do quadro de avisos

Desenhada em código no `EntityAvatar` (constantes `Board*` marcadas `PROVISÓRIO`), sem boneco nem círculo.

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Tábua | retângulo de 24×16 px, cor `#8a6a40`, borda de 1 px `#5a4028`, com a base 6 px acima do centro do tile | Placa de madeira simples, legível como objeto e menor que um boneco |
| Pés | dois postes de 3×8 px, cor `#5a4028`, da tábua até o centro do tile (a ponta de cima fica atrás da tábua) | Dá leitura de placa fincada no chão |
| Papel | dois retângulos de 6×5 px, cor `#e8e0c0`, sobre a tábua | Indica "avisos" sem texto |
| Altura para o nome (`TopHeight`) | 22 px acima do centro do tile | Topo da tábua; o nome, o marcador de missão e os números flutuantes ficam logo acima |

Ao piscar com o dano (que hoje não acontece com NPC), a tábua fica branca, como o círculo.

## Limitações conhecidas

- **Arco parado:** o arco do catálogo não tem folha de andar (`walk`), e o boneco parado usa o quadro 0 dela; por isso o arco da Kaela **não aparece** com ela parada. Fica nos dados para aparecer quando a arte tiver a folha.
- **Sem túnica, avental e martelo no catálogo:** as aproximações acima; peças próprias são trabalho de `área:arte`, fora da esteira.
- **Escudo no corpo feminino:** sem efeito aqui (só Bram, masculino, usa escudo).
