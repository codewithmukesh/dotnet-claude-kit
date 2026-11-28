---
name: architecture-advisor
description: >
  Architecture selection advisor for .NET applications. Asks structured questions
  about domain complexity, team size, system lifetime, compliance, and integration
  needs. Modular slices (a modular monolith built from vertical slices) is the
  default for business applications; the questionnaire switches to Vertical Slice
  (small single-area apps), Clean Architecture, or DDD when they fit better.
  Load this skill when the user asks "which architecture", "choose architecture",
  "set up project", "new project", "architecture decision", "restructure", or
  "how should I organize". Always load BEFORE any architecture-specific skill.
---

# Architecture Advisor

## Core Principles

1. **Start from the default, then test it** — For a business application, modular slices is the starting recommendation (ADR-008). Run the questionnaire to confirm it or to find the signals that point elsewhere. Never prescribe without asking, and never override an existing codebase's conventions.
2. **Right-size the architecture** — The best architecture is the simplest one that handles the project's actual complexity. CRUD apps do not need DDD. Startups do not need Clean Architecture. Match complexity to real requirements, not aspirations.
3. **Architecture is not permanent** — Every architecture has an evolution path. Start simple and add structure when complexity demands it. Document the decision so the team knows when to evolve.
4. **One default, three alternatives** — Modular slices is the default. Single-project Vertical Slice Architecture (VSA), Clean Architecture (CA) and DDD + Clean Architecture are fully supported alternatives, each with its own skill.

## The Architecture Questionnaire

Before recommending an architecture, ask questions across these 6 categories. Not every question applies to every project — skip irrelevant ones.

### Category 1: Domain Complexity

| # | Question | Low Signal | High Signal |
|---|----------|-----------|-------------|
| 1 | How many distinct business entities does the system manage? | < 10 entities | 20+ entities with relationships |
| 2 | Do business rules involve multiple entities interacting? | Rules are per-entity CRUD | Complex invariants across entity groups |
| 3 | Are there business workflows with multiple steps? | Simple request → response | Sagas, approval chains, state machines |
| 4 | Do domain experts use specialized vocabulary? | Generic terms (create, update) | Ubiquitous language (underwrite, adjudicate) |

### Category 2: Team & Organization

| # | Question | Low Signal | High Signal |
|---|----------|-----------|-------------|
| 5 | How large is the development team? | 1-3 developers | 8+ developers, multiple teams |
| 6 | Do different teams own different parts of the system? | Single team owns everything | Teams aligned to business domains |
| 7 | What is the team's experience level with .NET? | Junior or mixed | Senior, experienced with patterns |

### Category 3: System Lifetime & Scale

| # | Question | Low Signal | High Signal |
|---|----------|-----------|-------------|
| 8 | Expected system lifetime? | < 2 years, MVP/prototype | 5+ years, long-lived product |
| 9 | How many concurrent users or requests per second? | < 100 RPS | 1000+ RPS, variable load |
| 10 | Will the system need to scale independently by feature area? | Uniform load | Hot spots need independent scaling |

### Category 4: Regulatory & Compliance

| # | Question | Low Signal | High Signal |
|---|----------|-----------|-------------|
| 11 | Are there audit trail or compliance requirements? | Basic logging sufficient | Full audit trail, SOX/HIPAA/PCI |
| 12 | Do different parts of the system have different security boundaries? | Single auth boundary | Multi-tenant, data isolation |

### Category 5: Existing Codebase

| # | Question | Low Signal | High Signal |
|---|----------|-----------|-------------|
| 13 | Is this greenfield or brownfield? | Greenfield, starting fresh | Brownfield, migrating from legacy |
| 14 | Are there existing architectural patterns the team follows? | No established patterns | Strong conventions in place |

### Category 6: Integration Complexity

| # | Question | Low Signal | High Signal |
|---|----------|-----------|-------------|
| 15 | How many external systems does this integrate with? | 0-2 simple APIs | 5+ systems with complex contracts |
| 16 | Are there event-driven or async communication needs? | Synchronous request/response | Event sourcing, pub/sub, eventual consistency |

## Decision Matrix

Map questionnaire answers to architecture recommendations:

| Profile | Recommended Architecture | Why |
|---------|------------------------|-----|
| Business application with several areas (catalog, orders, billing, users), any team size | **Modular Slices** (default) | Modules keep areas apart through contracts; slices keep each feature in one folder; no mediator or Result library |
| Multiple bounded contexts, team-per-domain, possible later extraction | **Modular Slices** | Contracts and per-module schemas and outboxes make extraction a deployment change, not a rewrite |
| One business area, a few endpoints, small team, short lifetime | **Vertical Slice Architecture** | Same slice conventions without the module split; least ceremony |
| High domain complexity, specialized vocabulary, complex invariants | **DDD** (inside modular slices, or with Clean Architecture) | Aggregates protect invariants; the module structure still applies around them |
| Team standardised on layers, or brownfield N-tier | **Clean Architecture** | Familiar layering with correct dependency direction |
| Library, SDK, desktop or console app | No web architecture; use the matching template | Modules and endpoints do not apply |

### When Signals Conflict

If signals point to different architectures:

1. **Default to modular slices for business apps** — It costs little more than VSA on day one and avoids a restructure later. Drop to single-project VSA only when there is clearly one area.
2. **Domain complexity changes the inside of a module, not the outside** — Use DDD aggregates inside a module when invariants are heavy.
3. **Team familiarity matters** — A team experienced with CA will be more productive with CA than learning modular slices under deadline pressure.
4. **Existing code wins** — In a brownfield codebase, follow its architecture unless the user asks to change it.

## Patterns

### Modular Slices (Default)

A modular monolith whose modules are built from vertical slices.

```
src/
  Modularity/                          # IModule, IEndpoint, IHandler, ModuleDbContext, outbox, Problems
  Modules/
    Orders/Orders/Features/PlaceOrder/ # Endpoint, Handler, Request, RequestValidator
    Orders/Orders.Contracts/           # interfaces, records, integration events; no packages
    Catalog/...
  Api/  Worker/  Migrator/  AppHost/
```

**Best for:** Most business applications, from a two-person team with three areas to several teams owning modules.
**Load skill:** `modular-slices`

### Vertical Slice Architecture (VSA)

Organize by feature, not by layer. Each operation is a self-contained slice.

```
src/MyApp.Api/
  Features/
    CreateOrder/             # Endpoint, Handler, Request, Validator
    GetOrder/
  Persistence/AppDbContext.cs
```

**Best for:** One business area, small APIs, MVPs, short-lived tools.
**Load skill:** `vertical-slice`

### Clean Architecture (CA)

Concentric layers with dependency inversion. Domain at the center, infrastructure at the edge.

```
src/
  MyApp.Domain/              # Entities, interfaces, domain logic
  MyApp.Application/         # Use cases, DTOs, validation
  MyApp.Infrastructure/      # EF Core, external services
  MyApp.Api/                 # Endpoints, middleware
```

**Best for:** Medium complexity, long-lived systems, teams familiar with layered patterns.
**Load skill:** `clean-architecture`

### DDD + Clean Architecture

Clean Architecture with tactical DDD patterns: aggregates, value objects, domain events.

```
src/
  MyApp.Domain/              # Aggregates, value objects, domain events, domain services
  MyApp.Application/         # Use cases orchestrating aggregates
  MyApp.Infrastructure/      # Persistence, external service adapters
  MyApp.Api/                 # Thin endpoints
```

**Best for:** Complex domains, specialized vocabulary, strict invariants, experienced teams.
**Load skill:** `ddd` + `clean-architecture`

## Evolution Paths

Architecture is not a one-time decision. Systems evolve. Here are the common migration paths:

| From | To | Trigger | How |
|------|----|---------|-----|
| VSA | CA | Domain logic growing beyond handlers | Extract Domain + Application layers, keep features as use cases |
| VSA | Modular Slices | A second business area appears | Move features into `Modules/<Area>/`, add a Contracts project, give each module its own DbContext and schema |
| CA | DDD + CA | Invariants becoming complex, primitive obsession | Introduce aggregates, value objects, domain events |
| Layered monolith | Modular Slices | Teams stepping on each other, shared database coupling | Split into modules with own DbContexts, schemas and contracts |
| Modular Slices | DDD inside a module | One module's rules outgrow its handlers | Introduce aggregates in that module only |
| Modular Slices | Microservices | Independent scaling or deployment needs | Extract a module; its contracts become the API, its outbox forwards to a broker |

## Anti-patterns

### Picking Clean Architecture for a CRUD App

```
// BAD — 4 projects, 6+ files per feature for simple CRUD
src/MyApp.Domain/Entities/Product.cs
src/MyApp.Application/Products/CreateProduct/CreateProductCommand.cs
src/MyApp.Application/Products/CreateProduct/CreateProductHandler.cs
src/MyApp.Application/Products/CreateProduct/CreateProductValidator.cs
src/MyApp.Infrastructure/Persistence/ProductRepository.cs
src/MyApp.Api/Endpoints/ProductEndpoints.cs

// GOOD — a slice: one folder, no layers to cross
src/Modules/Catalog/Catalog/Features/CreateProduct/CreateProductEndpoint.cs
src/Modules/Catalog/Catalog/Features/CreateProduct/CreateProductHandler.cs
src/Modules/Catalog/Catalog/Features/CreateProduct/CreateProductRequest.cs
```

### DDD Everywhere

```
// BAD — value objects and aggregates for a settings table
public class UserSettings : AggregateRoot  // overkill
{
    public ThemeName Theme { get; private set; }  // value object for "dark"/"light"?
    public void ChangeTheme(ThemeName theme) { /* domain event? really? */ }
}

// GOOD — simple entity for simple data
public class UserSettings
{
    public Guid UserId { get; init; }
    public string Theme { get; set; } = "light";
}
```

### Premature Microservices

```
// BAD — splitting into 5 microservices on day one with 2 developers
OrderService (own repo, own DB, own CI/CD)
CatalogService (own repo, own DB, own CI/CD)
IdentityService (own repo, own DB, own CI/CD)
NotificationService (own repo, own DB, own CI/CD)
GatewayService (own repo, own CI/CD)

// GOOD — start with modular slices, extract a module when you have evidence
src/
  Modules/Orders/
  Modules/Catalog/
  Modules/Identity/
  Modules/Notifications/
```

### Skipping the Questionnaire

```
// BAD — scaffolding before asking anything
User: "Set up a new project for a todo app"
Agent: *immediately scaffolds 4-project CA solution*

// GOOD — ask first, then recommend
User: "Set up a new project for a todo app"
Agent: "Let me ask a few questions about your project to recommend the best architecture..."
Agent: *runs questionnaire: one area, one developer, so recommends single-project VSA*
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| New business application | Modular slices; confirm with the questionnaire |
| New project, unknown requirements | Start from modular slices, run the questionnaire |
| Simple single-area API, 1-3 developers | VSA (single project, same slice conventions) |
| Several business areas or teams | Modular slices |
| Complex domain, specialized vocabulary | Modular slices with DDD inside the complex modules, or DDD + Clean Architecture |
| Existing N-tier codebase, needs modernization | Clean Architecture (familiar migration) or modular slices if areas are clear |
| MVP / startup, speed is priority | VSA, or modular slices with two or three modules if areas are already known |
| Regulatory / compliance-heavy | Modular slices or Clean Architecture; both enforce boundaries in tests |
| Will need independent scaling later | Modular slices (extraction-ready) |
| Existing codebase with its own architecture | Keep it |
