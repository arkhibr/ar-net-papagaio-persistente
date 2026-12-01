# ADR: estrutura em 4 camadas globais no lugar do monólito modular

- **Status:** aceita
- **Data:** 2026-12-01
- **Decisão tomada por:** solicitante da revisão ARKH-2 (aceite registrado pela coordenação da squad)
- **Diverge de:** [`arquitetura/01-estrutura-de-projetos-monolito-modular.md`](../../arquitetura/01-estrutura-de-projetos-monolito-modular.md), [`arquitetura/04-comunicacao-entre-modulos.md`](../../arquitetura/04-comunicacao-entre-modulos.md) e o inventário de testes de [`arquitetura/13-estrategia-de-testes.md`](../../arquitetura/13-estrategia-de-testes.md)
- **Numeração:** a definir. Os ADRs citados no código (`ADR-0009`, `ADR-0014`) não estão versionados neste repositório, então não há como saber o próximo número livre.

## Contexto

A arquitetura de referência (`arquitetura/01`) organiza um sistema .NET como **monólito modular**. Cada bounded context é um módulo com um projeto `{Modulo}` (Domain, Application e Infrastructure fundidos, tudo `internal`) e um projeto `{Modulo}.Contracts` (a única superfície pública). Um `SharedKernel` guarda o mecanismo transversal, e a `Api` só referencia `Contracts`. Nesse modelo, a fronteira entre módulos é garantida primeiro pelo compilador e só depois por teste arquitetural.

Até a `main` (`3e74eaa`), o sistema seguia esse modelo, com dois módulos (`Catalogo` e `Chamados`), seus `Contracts` e um `SharedKernel`.

A branch `refactor/camadas-globais` reorganizou a solução em quatro projetos de produção, cada um com uma camada para **todos** os contextos:

```text
Chamados.Domain          ← não depende de nada da solution
Chamados.Application     → Domain
Chamados.Infrastructure  → Application
Chamados.Api             → Application, Infrastructure   (composition root + BFF)
```

Os contextos `Chamados` e `Catalogo` passam a ser subpastas e namespaces dentro de cada camada (`Application.Commands.Catalogo`, `Domain.Entities.Chamados` etc.).

## Alternativas consideradas

| Alternativa | A favor | Contra |
|---|---|---|
| **A. Manter o monólito modular** (referência) | Fronteira entre contextos garantida pelo compilador; extração de um módulo é barata; segue o padrão corporativo | Mais projetos e mais cerimônia (`Contracts`, `SharedKernel`) para um sistema com dois contextos pequenos |
| **B. 4 camadas globais** (adotada) | Estrutura conhecida (Clean Architecture horizontal); uma camada por projeto deixa a direção de dependência visível no grafo de projetos; menos projetos | A fronteira entre contextos passa a depender só de convenção e de teste arquitetural; extrair um contexto exige reagrupar código espalhado por 4 assemblies |
| **C. Híbrido: camadas globais com um projeto `Contracts` por contexto** | Recupera parte da fronteira pelo compilador | Não foi pedido; custo intermediário sem demanda declarada |

## Decisão

Adotar a **alternativa B: 4 camadas globais**, como estilo oficial deste sistema.

A motivação detalhada da troca não foi registrada pelo solicitante e está listada em "Pendências".

## O que se preserva da referência

- **A direção de dependência** (Ports & Adapters, `arquitetura/01`): `Domain ← Application ← Infrastructure ← Api`, garantida pelas referências de projeto e por `CamadasTests`.
- **A pureza do Domain:** sem EF Core, Mediator, FluentValidation nem ASP.NET Core.
- **O isolamento de dados por contexto:** um `DbContext` e um arquivo SQLite por contexto (`chamados.db`, `catalogo.db`), mais o `bff.db`. Cada contexto tem o próprio `IUnitOfWork`, registrado como serviço keyed pela chave do contexto (`Contextos.Chamados` e `Contextos.Catalogo`).
- **A comunicação entre contextos só por mensagem:** um contexto lê o outro despachando uma `Query` do outro via `ISender`, nunca injetando repositório, entidade ou `DbContext` alheio (`arquitetura/04`).
- **Handlers e validators `internal`**, garantido por `MensagensTests`.

## O que muda em relação à referência

| Regra da referência | Como fica neste sistema |
|---|---|
| `{Modulo}.Contracts` é a única superfície pública do módulo | Não há projeto `Contracts`. A superfície pública de um contexto são os `Command`/`Query`/DTO `public` em `Chamados.Application.{Commands\|Queries}.{Contexto}` |
| Tudo fora de `Contracts` é `internal` | Entidades de domínio, portas (`Application.Interfaces`) e mensagens são `public`, porque cada camada é um assembly diferente. Só handlers, validators e implementações de Infrastructure continuam `internal` |
| `Api` referencia só `Contracts` | `Api` referencia `Application` e `Infrastructure` (composition root). `CamadasTests` proíbe controllers de dependerem de `Infrastructure` |
| Fronteira entre módulos: compilador e teste | Fronteira entre contextos: **só teste** (`ContextosTests`, por namespace) |
| `SharedKernel` com `Result`, exceções e behaviors | `Result`, exceções e behaviors ficam em `Chamados.Application`. `AggregateRoot`, `DomainException`, `IDomainEvent` e `IAuditable` ficam em `Chamados.Domain.Common` |
| Projetos de teste por módulo (`{Modulo}.Domain.UnitTests` etc.) | Um projeto de teste por camada: `Chamados.Domain.UnitTests`, `Chamados.Application.UnitTests`, `Chamados.Api.IntegrationTests` e `Chamados.ArchitectureTests` |

## Consequências

**Positivas**

- Uma estrutura única e previsível: qualquer pessoa encontra a camada pelo nome do projeto.
- Menos projetos, e nenhum `Contracts`/`SharedKernel` para manter.
- A direção de dependência é verificável no próprio grafo de projetos.

**Negativas e riscos aceitos**

1. **A fronteira entre contextos deixa de ser garantida pelo compilador.** Um handler de `Chamados` que injete uma porta de `Catalogo` compila sem aviso. A única proteção é `ContextosTests`, que hoje tem lacunas conhecidas (ver "Salvaguardas pendentes").
2. **Não existe contrato publicado por contexto.** Qualquer `Command`/`Query` público de um contexto pode ser despachado pelo outro, inclusive os de administração.
3. **O dono de cada mensagem é deduzido do namespace.** `ModuleRouter` mapeia namespace para contexto para escolher o `IUnitOfWork`, o `IIdempotencyStore` e o `IAuthorizationContext` keyed. Mover um tipo de pasta pode mudar o contexto usado, ou causar falha em tempo de execução.
4. **Extrair um contexto como serviço fica mais caro.** O código de cada contexto está espalhado por 4 assemblies. O custo cresce com cada nova funcionalidade.
5. **O contrato HTTP fica mais perto do domínio.** Alguns requests da `Api` usam enums de `Chamados.Domain.Enums`.

## Salvaguardas pendentes

Estas medidas reduzem os riscos acima. O detalhamento técnico fica com o Tech Lead:

1. Fechar as lacunas de `ContextosTests`:
   - incluir na regra os serviços que não dependem de `DbContext`;
   - separar `Repositories`, `Services` e `Persistence/Entities` por subpasta de contexto;
   - proibir que controllers usem entidades de domínio ou portas de repositório.
2. Definir uma superfície explícita por contexto (por exemplo, um namespace `...{Contexto}.Contracts` dentro de `Application`) e testar que um contexto só despacha mensagens do outro por ela.
3. Declarar o contexto dono de cada mensagem de forma explícita (marcador ou atributo), em vez de deduzi-lo do namespace, ou consolidar a persistência se o isolamento por arquivo deixar de ser objetivo (depende do motivo do `ADR-0014`).
4. Desacoplar os requests HTTP dos enums de domínio.

## Critério para rever esta decisão

Reabrir a decisão (voltar ao monólito modular, ou adotar a alternativa C) se aparecer qualquer um destes sinais, que são os mesmos critérios de promoção de `arquitetura/01`:

- um candidato real de extração de contexto como serviço;
- times diferentes mantendo cada contexto;
- um terceiro contexto de negócio.

## Pendências

1. Qual foi a motivação da troca (simplicidade, uso didático, padronização com outros sistemas, outra)? Deve ser registrada aqui.
2. Qual é a numeração oficial deste ADR, e onde ficam versionados `ADR-0009` e `ADR-0014`?
