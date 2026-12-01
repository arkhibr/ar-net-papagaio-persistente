# Arquitetura do sistema

> Complementa o plano de implementação da funcionalidade que originou este documento. Este documento descreve a topologia completa do sistema (cliente Angular, BFF, camadas de API/serviços, banco de dados e o que fica compartilhado entre sistemas), decidida documento por documento de `arquitetura/`.
>
> **Estilo adotado: 4 camadas globais** (`Chamados.Domain`, `Chamados.Application`, `Chamados.Infrastructure`, `Chamados.Api`), divergindo conscientemente do monólito modular de `arquitetura/01`. A decisão, as alternativas e as consequências estão em [`docs/adr/ADR-camadas-globais.md`](docs/adr/ADR-camadas-globais.md).

## Visão geral

```mermaid
graph TD
    subgraph Browser["Navegador"]
        Angular["Angular SPA<br/>cliente fino"]
    end

    subgraph Processo["Processo único: Chamados.Api (4 camadas globais)"]
        Api["Chamados.Api<br/>papel de BFF: Auth + Sessão + CSRF<br/>+ composition root"]
        Pipeline["Pipeline (Mediator)<br/>Logging → Validation → Authorization → Idempotency → Caching → UnitOfWork"]
        Handler["Chamados.Application<br/>handlers dos contextos Chamados e Catalogo"]
        Domain["Chamados.Domain<br/>agregados dos contextos Chamados e Catalogo"]
        Infra["Chamados.Infrastructure<br/>EF Core: ChamadosDbContext, CatalogoDbContext"]
    end

    subgraph Dados["SQLite (um arquivo por contexto)"]
        DbChamados[("chamados.db<br/>Chamado, auditoria, idempotência")]
        DbCatalogo[("catalogo.db<br/>equipes, categorias, membros")]
        DbBff[("bff.db<br/>sessão + chaves de Data Protection")]
    end

    Angular -->|"HTTPS, mesma origem<br/>cookie de sessão + CSRF"| Api
    Api --> Pipeline --> Handler --> Domain
    Handler --> Infra
    Infra --> DbChamados
    Infra --> DbCatalogo
    Api -.->|valida sessão| DbBff
```

Um único deployable (`Topologia A` de `17-bff-angular-e-comunicacao.md`), organizado em **4 camadas globais**, com **dois contextos de negócio** (`Chamados` e `Catalogo`) que atravessam as camadas como subpastas e namespaces. Cada contexto tem o próprio `DbContext` e o próprio arquivo SQLite, e o BFF tem um terceiro. Não há hoje sistema externo: a seção "Informação compartilhada entre sistemas", abaixo, descreve o padrão que entra em vigor se isso mudar, não algo já implementado.

## Cliente Angular

Conforme `17-bff-angular-e-comunicacao.md`:

- Não controla protocolo de autenticação, não guarda access/refresh token, não conhece endpoint de sistema externo.
- Não decide autorização: usa o que o backend devolve (`GET /api/me`: nome, papéis) só para esconder/mostrar elemento de tela. Autorização real é sempre no backend (`12-autorizacao-por-recurso.md`).
- `HttpClient` com `withCredentials`, sem interceptor de token, sem biblioteca OIDC no cliente.
- Um único interceptor HTTP centraliza o contrato de erro (`06-contrato-erro-http-idempotencia-e-concorrencia.md`): `401` → login, `403` → acesso negado explícito (papel genérico via `[Authorize(Roles=...)]` ou `AuthorizationDeniedException` dependente de dado, dois mecanismos distintos), `409` → idempotência/concorrência, `400` → mapeia campo a campo para o formulário. O corpo segue RFC 9457 (Problem Details), com `errors[]` sempre presente em 400, o que dá ao interceptor um único caminho de código para o mapeamento, sem precisar ramificar por tipo de exceção.
- Mesma origem em produção, sem CORS:

```text
/          Angular (SPA)
/auth/*    autenticação, login, logout, sessão
/api/*     funcionalidades de negócio (contextos Chamados e Catalogo)
```

## BFF

Uma única aplicação e um único cliente; o BFF adota a Topologia A de `17-bff-angular-e-comunicacao.md`: o próprio projeto `Chamados.Api` cumpre o papel de BFF (termina o fluxo de autenticação, guarda token só no servidor, expõe sessão via cookie, medeia CSRF) e é o composition root do backend, sem processo separado. Em produção, um proxy reverso fica na frente (decisão D4 de `adaptacao-bff-angular.md`): serve os estáticos do Angular e repassa `/api` e `/auth` para a Api na mesma origem. Ele não assume nenhuma parte do papel de BFF (sessão, CSRF e autenticação continuam na Api).

Justificativa de não forçar a Topologia B (BFF fisicamente separado): o backend inteiro é um único processo, sem outro deployable e sem outro canal/cliente além deste Angular. Introduzir BFF separado adicionaria HTTP interno, autenticação entre serviços e mais um deployable sem ganho correspondente, exatamente o custo que `04-comunicacao-entre-modulos.md` evita para comunicação _dentro_ do processo.

Um BFF por aplicação: não há BFF por contexto. Um novo contexto de negócio continua atrás do mesmo `Chamados.Api`/BFF; só cria um segundo BFF se surgir um frontend genuinamente diferente desta aplicação.

### Onde a requisição cruza para dentro do backend

```mermaid
sequenceDiagram
    participant Angular
    participant Api as Api (BFF)
    participant Pipeline as Pipeline (Mediator)
    participant Handler
    participant Domain

    Angular->>Api: POST /api/v1/{recurso}/{id}/{sub-recurso}/{acao}<br/>cookie de sessão + header antiforgery
    Api->>Api: valida sessão → ICurrentUser<br/>valida CSRF
    Api->>Pipeline: ISender.Send(Command)
    Note over Pipeline: Logging → Validation → Authorization → Idempotency → Caching → UnitOfWork
    Pipeline->>Handler: Handle(command)
    Handler->>Domain: carrega agregados, invoca método de negócio
    Handler-->>Api: Result<T> ou exceção
    Api-->>Angular: resposta HTTP (contrato de erro padrão, 06)
```

## Camadas de API/serviços

Quatro projetos de produção, um por camada, compartilhados pelos dois contextos de negócio (ver o ADR citado no início). O contexto aparece como subpasta e namespace dentro de cada camada: `Commands/Chamados`, `Commands/Catalogo`, `Entities/Chamados`, `Persistence/Configurations/Catalogo` etc.

```text
Chamados.Domain          não referencia nenhum projeto da solution
Chamados.Application     → Chamados.Domain
Chamados.Infrastructure  → Chamados.Application
Chamados.Api             → Chamados.Application, Chamados.Infrastructure   (composition root)
```

| Camada | Responsabilidade | O que nunca faz |
| --- | --- | --- |
| **`Chamados.Api`** | Controller fino: traduz requisição HTTP em `Command`/`Query` via `ISender`, e resultado em resposta HTTP. Papel de BFF (auth/sessão/CSRF, código em `Bff/`). Composition root: `AddApplication()` e depois `AddInfrastructure(configuration)` em `Program.cs`. | Regra de negócio, acesso a `DbContext` ou a `Chamados.Infrastructure` a partir de controller, autorização dependente de dado (isso é `Application`, `12`) |
| **`Chamados.Application`** | `Command`/`Query`/handler dos dois contextos (CQRS via Mediator, `03`); portas (`Interfaces/`, `Interfaces/{Contexto}/`); pipeline behaviors (`Logging`, `Validation`, `Authorization`, `Idempotency`, `Caching`, `UnitOfWork`); `Result`, `PagedResult` e exceções de aplicação; roteamento de contexto (`Routing/`: `ModuleRouter`, `IModuleService<T>`) | Regra de negócio do agregado, mapeamento EF Core, dependência de ASP.NET Core, chamar `SaveChanges` (o commit é único, no `UnitOfWorkBehavior`, `25`) |
| **`Chamados.Domain`** | Agregados e entidades (`Entities/{Contexto}`), enums, eventos de domínio (`Events/{Contexto}`), invariantes; base comum em `Common/` (`AggregateRoot`, `DomainException`, `IDomainEvent`, `IAuditable`) | Autorização (nunca mora no agregado, `12`), acesso a configuração, dependência de `HttpContext`/EF Core/Mediator/FluentValidation |
| **`Chamados.Infrastructure`** | Um `DbContext` por contexto (`ChamadosDbContext`, `CatalogoDbContext`), `IEntityTypeConfiguration`, repositórios, `IUnitOfWork` por contexto (com materialização da auditoria em `ChamadosUnitOfWork`, `21`), adapters das portas de `Application`, health checks | Regra de negócio; expor tipos de implementação (são `internal`; públicos só `DependencyInjection` e as classes de opções) |

**Superfície pública de um contexto.** Não há projeto `Contracts`. O que um contexto expõe ao outro e à `Api` são os `Command`/`Query`/DTO `public` de `Chamados.Application.{Commands|Queries}.{Contexto}`. Handlers e validators são `internal`.

**Contexto dono de cada mensagem.** `AddApplication` registra, por contexto, os namespaces das suas mensagens (`AddModuleRoute`). Os behaviors usam `IModuleService<T>` para obter o `IUnitOfWork`, o `IIdempotencyStore` e o `IAuthorizationContext` registrados como serviço keyed pela chave do contexto (`Contextos.Chamados` e `Contextos.Catalogo`). Mover um `Command`/`Query` de namespace muda o contexto ao qual ele pertence.

**Fitness functions** (`13`, projeto `tests/Chamados.ArchitectureTests`, NetArchTest):

| Teste | O que garante |
| --- | --- |
| `CamadasTests` | Direção de dependência `Domain ← Application ← Infrastructure ← Api`; `Domain` sem EF Core, Mediator, FluentValidation nem ASP.NET Core; `Application` sem EF Core nem ASP.NET Core; controllers sem dependência de `Infrastructure` |
| `ContextosTests` | Por namespace: a `Application`, o `Domain` e a configuração de persistência de um contexto não usam entidade, evento nem porta do outro; repositórios e serviços que usam o `DbContext` de um contexto não usam o do outro |
| `MensagensTests` | Toda mensagem tem handler; handlers e validators continuam `internal` |

Como a fronteira entre contextos não é mais garantida pelo compilador, esses testes são a **única** proteção dela. As lacunas conhecidas e as salvaguardas pendentes estão no ADR.

## Transação, escrita e leitura

Escrita (`25-transacao-e-unit-of-work.md`): cada `Command` tem uma transação e um commit único, no `UnitOfWorkBehavior` (envelope interno do handler), nunca no handler — o handler encena a escrita no repositório e retorna `Result`; o commit acontece só em caso de sucesso. Cada contexto tem o próprio `IUnitOfWork` (`ChamadosUnitOfWork`, `CatalogoUnitOfWork`), escolhido pelo contexto dono do `Command`; uma transação nunca abrange os dois bancos. Na mesma transação entram, atômicos, a mudança do agregado, o registro de idempotência e, em `Chamados`, o registro de auditoria (`21`), materializado pelo próprio `ChamadosUnitOfWork` a partir dos eventos `IAuditable` antes do `SaveChanges`. Ainda não há Outbox nem publicação de eventos de domínio para outros handlers. `RowVersion` (concorrência otimista, `06`) é traduzido de `DbUpdateConcurrencyException` para `ConcurrencyException` num único ponto, o `UnitOfWork` — nenhum handler nomeia a exceção do EF Core.

Leitura (`27-leitura-e-query-side.md`): toda `Query` lê com `AsNoTracking` e projeta direto para o DTO no banco (`.Select`), sem materializar o agregado; o escopo por linha (`14`, por `UserId`) vem antes da projeção. Rastreamento é exclusivo do lado de escrita (o `Command` carregando o agregado para mutar).

## Banco de dados

```mermaid
graph LR
    subgraph SQLite["SQLite: um arquivo por DbContext"]
        DbChamados[("chamados.db (ChamadosDbContext)<br/>Chamado, RegistroAuditoria, IdempotencyRecord")]
        DbCatalogo[("catalogo.db (CatalogoDbContext)<br/>Equipe, CategoriaDeServico, MembroDeEquipe")]
        DbBff[("bff.db (BffDbContext)<br/>User, AuthSession, ExternalIdentity, UsuarioPapeis,<br/>credenciais locais, chaves de Data Protection")]
    end
```

- Um arquivo SQLite por contexto de negócio, mais o do BFF (`ADR-0014`, citado no código e não versionado neste repositório). A connection string de cada um fica nas seções `Chamados`, `Catalogo` e `Bff` da configuração.
- Nenhum contexto referencia `DbSet`, `DbContext` ou configuração EF do outro (`04`). Como os dois contextos estão no mesmo assembly, isso é garantido por `ContextosTests`, e não pelo compilador.
- `RowVersion` (shadow property) nos agregados de `Chamados` que sofrem concorrência otimista (`06`), complementar à `Idempotency-Key`; o conflito é traduzido para `ConcurrencyException` no `UnitOfWork` (ponto único de commit, `25`).
- Sessão (`AuthSession`, `User`, `ExternalIdentity`) e a chave de criptografia de cookie (Data Protection) ficam em banco relacional (`bff.db`, decisão D3), pelo critério de `10`: "o store concreto é escolha de infraestrutura; reaproveitar o que a aplicação já opera evita introduzir peça nova". Isso passa a ser obrigatório quando houver mais de uma réplica do processo atrás de um load balancer.
- Registro de auditoria (`21`) gravado na mesma transação de negócio, materializado no `ChamadosUnitOfWork`.
- Schema criado por `EnsureCreated` só em Development; **ainda não há migrations**. Quando existirem, seguem o padrão expand/contract de `22-migracao-de-schema.md` para mudanças breaking.
- O banco de produção (manter SQLite ou adotar outro SGBD) não está decidido neste documento.

## Autenticação e sessão

```text
IdP (protocolo a definir) → token/assertion validada → identidade externa
  → identidade interna (UserId canônico) → sessão server-side → cookie HttpOnly/Secure
  → ClaimsPrincipal → ICurrentUser → Authorization → Application/Domain
```

- Backend é a fronteira de confiança, nunca o browser (`11`). Token nunca vive no Angular.
- Identidade interna (`UserId`) independente do protocolo do IdP, via `ExternalIdentity`: permite trocar o protocolo (ex.: de um IdP institucional para OIDC) sem alterar sessão nem aplicação.
- `SecurityVersion` em `User`/`AuthSession` para invalidar todas as sessões de um usuário sem localizar cada uma.
- Qual IdP concreto (institucional, Azure AD, OpenIddict próprio) não está decidido neste plano: é lacuna a levantar com o solicitante antes de `persistencia-e-integracao` desenhar `ExternalIdentity`, não coberta pela especificação clarificada original.

## Autorização por recurso

Duas camadas: papel genérico (`[Authorize(Roles=...)]`, nativo do framework, na Api) para regras do tipo "só um papel específico pode executar esta ação administrativa"; `IRequiresAuthorization`/`AuthorizationBehavior` (Application) para regras dependentes de dado, do tipo "só quem está associado a este recurso pode operar sobre ele"; filtro de dado (`14`) para regras do tipo "o usuário só enxerga o próprio registro".

## Informação compartilhada entre contextos (dentro do mesmo sistema)

Aplicável hoje: `Chamados` depende de dados de `Catalogo` (equipe responsável e SLA da categoria, vínculo técnico-equipe). O mecanismo de `04` vale com uma adaptação: o papel de `{Modulo}.Contracts` é feito pelas mensagens públicas de `Chamados.Application.{Commands|Queries}.{Contexto}`.

| Necessidade | Mecanismo |
| --- | --- |
| Leitura pontual de contexto alheio | `Query` pública do outro contexto, despachada via `ISender`. Exemplos implementados: `AbrirChamadoCommandHandler` usa `ResolverEquipeESlaQuery`; `ChamadoAuthorizationContext` usa `EhMembroDaEquipeQuery`; `EquipeDoUsuarioResolver` usa `ResolverEquipeDoTecnicoQuery` |
| Escrita que reage a evento de outro contexto | Ainda sem cenário. Quando houver: handler no contexto que reage, despachando `Command` do contexto dono via `ISender` depois do commit; nunca injeção direta |
| Tela juntando os dois contextos, baixo volume | Composição na borda (classe própria da `Api`, nunca inline no controller; nunca regra de negócio na composição) |
| Composição repetida ou volume alto | Read model dedicado, projeção assíncrona via Outbox (`05`) |
| Consulta direta aos dois bancos | Exceção restrita, exige aprovação explícita em revisão de arquitetura |

Proibido: um contexto injetar repositório, porta (`Application.Interfaces.{Contexto}`), entidade ou `DbContext` do outro. O grafo entre contextos deve continuar acíclico (`04`): hoje só `Chamados` consulta `Catalogo`.

## Informação compartilhada entre sistemas

Não aplicável hoje: especificação clarificada confirma "sistema novo, sem legado". Padrão que entraria em vigor se uma integração externa surgir (ex.: sistema externo dono de um dado mestre usado por um contexto):

```text
Chamados.Application/Interfaces/{Contexto}
  IServicoExterno              — interface, só o que o contexto precisa saber

Chamados.Infrastructure/Legacy (ou equivalente)
  ServicoExternoAdapter         — implementação concreta, ACL (07)
  ServicoExternoHealthCheck
  ServicoExternoResilienceOptions (timeout + circuit breaker + retry seletivo)
```

- Todo adapter resiliente por padrão (`07`): num processo único, todos os contextos compartilham o mesmo pool de threads, então uma chamada externa lenta sem proteção degrada contextos não relacionados.
- Identidade técnica (BasicAuth/API key/client credentials) nunca é identidade do usuário; quando o sistema externo precisa saber quem originou a operação, o identificador vem de `ICurrentUser.UserId` gerado pelo próprio backend, nunca reaproveitado de header do usuário.
- Chamada síncrona (Api, com timeout curto e fallback explícito) quando o usuário precisa do dado na mesma resposta HTTP; via Outbox + worker (`05`) quando o efeito pode acontecer depois ou precisa de entrega garantida através de uma queda de processo.

## Configuração e segredos

- Só `Chamados.Api` (composition root) e `Chamados.Infrastructure.DependencyInjection` leem `IConfiguration` diretamente; `Domain` nunca lê configuração (`10`).
- Segredo de produção nunca em arquivo versionado nem embutido em imagem: secret store gerenciado (mecanismo concreto é escolha de infraestrutura de deploy, não de arquitetura de código).
- Configuração usada em mais de um lugar vira `IOptions<T>` com `.ValidateDataAnnotations().ValidateOnStart()`.

## Observabilidade

`LoggingBehavior` cobre log de Command/Query e tempo de execução; correlação via `HttpContext.TraceIdentifier` nativo. Sem gatilho para OpenTelemetry nesta topologia (critério sistêmico de `15`): um processo só, sem worker separado, sem integração síncrona externa. Decisão consciente de adiar, revisável se um desses dois aparecer.

## Lacunas e decisões pendentes desta visão de topologia

1. **Qual IdP concreto** autentica o usuário: **resolvido de forma provisória** (decisão D1 de `adaptacao-bff-angular.md`). Enquanto o IdP não é escolhido, o BFF autentica com um provedor local de credenciais (página `/auth/login` no backend, B10), tratado como mais um provedor externo (`ExternalIdentity` com `Provider = "local"`). `ExternalIdentity` e `AuthSession` já existem no `BffDbContext`. **A escolha do IdP continua em aberto**; quando acontecer, entra como mais um provedor (B9) e o Angular não muda.
2. **Quantas réplicas do processo** são esperadas em produção: continua sem número, mas deixou de bloquear. A sessão server-side e as chaves de Data Protection já ficam em banco relacional (decisão D3), então mais de uma réplica funciona desde o dia um.

Decisões tomadas para o BFF (`adaptacao-bff-angular.md`, seção 2):

| # | Decisão | Escolha |
|---|---|---|
| D1 | IdP e protocolo | Provisório: provedor local de credenciais no BFF (B10). IdP definitivo em aberto |
| D2 | De onde vêm os papéis | Tabela interna `UsuarioPapeis`, resolvida a cada requisição |
| D3 | Store da sessão e das chaves de Data Protection | Banco relacional (`BffDbContext`) |
| D4 | Como o SPA é servido em produção | Proxy reverso na frente, roteando `/` para os estáticos e `/api`, `/auth` para a Api. A Api não serve o build |
| D5 | Login de desenvolvimento | `/dev/login` só em Development, como atalho dentro da página de login do backend |
3. Pendências específicas de regra de negócio da funcionalidade que originou este documento continuam valendo e não são repetidas aqui.

## Referências

- `docs/adr/ADR-camadas-globais.md` (decisão de estilo deste sistema)
- `arquitetura/01-estrutura-de-projetos-monolito-modular.md`
- `arquitetura/02-dominio-hibrido.md`
- `arquitetura/03-commands-e-queries.md`
- `arquitetura/04-comunicacao-entre-modulos.md`
- `arquitetura/05-processamento-assincrono-e-eventos.md`
- `arquitetura/06-contrato-erro-http-idempotencia-e-concorrencia.md`
- `arquitetura/07-integracao-legado-acl.md`
- `arquitetura/09-convencoes-rest-api.md`
- `arquitetura/10-configuracao-e-segredos.md`
- `arquitetura/11-autenticacao-e-sessao.md`
- `arquitetura/12-autorizacao-por-recurso.md`
- `arquitetura/13-estrategia-de-testes.md`
- `arquitetura/14-filtro-de-dados.md`
- `arquitetura/15-observabilidade.md`
- `arquitetura/17-bff-angular-e-comunicacao.md`
- `arquitetura/21-auditoria.md`
- `arquitetura/22-migracao-de-schema.md`
- `arquitetura/25-transacao-e-unit-of-work.md`
- `arquitetura/27-leitura-e-query-side.md`
