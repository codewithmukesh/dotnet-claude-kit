# Skill Benchmark Report

> Replaces the 2026-03-06 snapshot (47 skills). Generated 2026-12-01 for dotnet-agent-kit 0.15.0: 37 skills (26 knowledge, 11 workflow).

## Executive summary

- **Structure.** All 37 skills pass the structural budget check (`python3 .github/scripts/check_budgets.py`). Every knowledge skill has Core Principles, Patterns, Anti-patterns and a Decision Guide. Every workflow skill has What, When, How, Example and Related.
- **Value-add.** Measured against Claude's base knowledge, 18 skills rate HIGH, 12 MEDIUM and 7 LOW. Only 7 README eval cases have published scores, and they back ef-core, openapi, error-handling, minimal-api, testing, migrate and architecture-advisor. Every other rating is marked `case` (an eval case exists but has no published score) or `judgement`.
- **Size.**
  - SKILL.md files total 8,679 lines, about 87,100 tokens (chars/4).
  - On-demand `references/` add about 66,900 tokens across 37 files. They load only when a skill asks for them.
  - Always-loaded descriptions are 14,848 characters. Including agents it is 15,438, about 3,860 tokens.
- **Contradictions.** Two samples contradicted the current rules, one in authentication and one in resilience. Both were fixed in 0.15.0. No skill recommends Wolverine or the repository pattern. Swashbuckle and `DateTime.Now` appear only in BAD examples or as detection targets.
- **March problems.** The issues the March report raised no longer exist, because those skills were merged or rewritten. That covers clean-architecture endpoint wiring, logging/OpenTelemetry duplication and the duplicated project-setup migration text.

## Method and limits

| Item | How measured |
|---|---|
| Lines / tokens | Line count and chars/4 of SKILL.md. References counted separately. |
| Description cost | Characters of the frontmatter `description`, the always-loaded part. |
| Compliance | Heading checks by script plus `check_budgets.py`. Knowledge ≤400 lines, workflow ≤200. |
| Value-add | Judgement unless Evidence says `eval` (score in the README EVAL-TABLE) or `case` (case in `evals/cases/`, no published score). Case-to-skill mapping is inferred from case names. |
| Overlap | `grep` across `skills/` for the conflicts listed under Cross-skill findings. |

Token counts are estimates, not tokenizer output. Eval scores come from one model with few runs per case, so read them as direction, not precision. Sizes were measured before the two 0.15.0 fixes; resilience and authentication are slightly smaller now.

## Size summary

| Group | Skills | Lines | ~Tokens | Largest SKILL.md (~tokens) |
|---|---:|---:|---:|---|
| Knowledge | 26 | 6,881 | ~68,100 | ef-core 3,916 |
| Workflow | 11 | 1,798 | ~19,000 | spec 2,257 |
| Tier HIGH | 18 | 4,803 | ~49,300 | |
| Tier MEDIUM | 12 | 2,504 | ~26,500 | |
| Tier LOW | 7 | 1,372 | ~11,400 | |

Skills near a limit:

- **Knowledge skills:** ef-core 399/400 lines, console-cli 334, testing 334.
- **Workflow skills:** spec 195/200, migrate 193, verify 192, dotnet-init 191.

In the tables below, Type is K (knowledge) or W (workflow). References are estimated tokens and file count.

## Tier 1: HIGH value-add (18)

| Skill | Type | Lines | ~Tokens | Desc chars | References | Evidence | Why |
|---|---|---:|---:|---:|---:|---|---|
| ef-core | K | 400 | 3916 | 509 | 2949 (1) | eval | Three cases: named filters 0.75→1.0, exact 10.0.x pin 0.5→1.0, repository pushback 0→1.0 |
| messaging | K | 321 | 3718 | 406 | - | judgement | Built-in outbox, Rebus (MIT), the MassTransit v9 licence trap. Training data is thin here |
| resilience | K | 375 | 3587 | 404 | 2289 (1) | judgement | Polly v8 / Microsoft.Extensions.Http.Resilience. Claude defaults to v7 syntax |
| modular-slices | K | 289 | 3488 | 439 | 17640 (5) | judgement | Kit-specific module, contracts and outbox rules |
| architecture-advisor | K | 251 | 3403 | 420 | 13300 (4) | case | Stops Claude defaulting to Clean Architecture |
| resource-authorization | K | 300 | 3292 | 544 | - | eval 0.33→1.0 | IDOR / object-level checks. Base Claude stops at `RequireAuthorization` |
| minimal-api | K | 270 | 2856 | 419 | 1538 (1) | eval | TypedResults case. `IEndpoint` discovery is a kit convention |
| error-handling | K | 260 | 2808 | 380 | - | eval | TypedResults unions 0.63→1.0. ProblemDetails with stable codes |
| api-hardening | K | 234 | 2764 | 566 | - | eval: no lift (1.0/1.0) | `KnownNetworks` is obsolete in .NET 10 (ASPDEPR005), but the docs page still shows it. Covers forwarded-header trust and body limits |
| testing | K | 334 | 2678 | 419 | 3394 (1) | eval | xUnit v3 + Testcontainers 0.63→1.0. No in-memory database |
| native-aot | K | 221 | 2607 | 402 | - | case | AOT trimming and source-generation constraints |
| rate-limiting | K | 224 | 2569 | 553 | - | eval 0.40→1.0 | Per-caller partitions, the default-503 trap, multi-instance limits. Base Claude gives one global window |
| openapi | K | 301 | 2371 | 398 | 1354 (1) | eval | 0.67–0.83→1.0. Built-in OpenAPI + Scalar, not Swashbuckle |
| opentelemetry | K | 268 | 2275 | 388 | - | case | `UseOtlpExporter` conflicts, `IMeterFactory` |
| verify | W | 192 | 2047 | 460 | 8257 (3) | case | route-verify and route-security load it. Its security checks cover .NET 10 specifics |
| migrate | W | 193 | 1877 | 394 | 1244 (1) | case | Licence traps (MediatR, AutoMapper, MassTransit) and exact-version pinning |
| aspire | K | 187 | 1616 | 366 | - | judgement | AppHost and service-discovery APIs post-date training |
| caching | K | 183 | 1425 | 367 | - | case | HybridCache, which post-dates training |

## Tier 2: MEDIUM value-add (12)

| Skill | Type | Lines | ~Tokens | Desc chars | References | Evidence | Why |
|---|---|---:|---:|---:|---:|---|---|
| instinct-system | K | 278 | 3464 | 398 | 2366 (1) | judgement | Kit-specific learning framework. No eval, and large for its value |
| console-cli | K | 334 | 3386 | 384 | - | judgement | The System.CommandLine 2.x API changed recently. The rest is well known |
| desktop-mvvm | K | 322 | 3263 | 347 | 3529 (1) | case | Avalonia and WPF MVVM |
| spec | W | 195 | 2257 | 398 | - | case | route-spec confirms it loads. Spec-first process |
| logging | K | 211 | 2168 | 404 | 2332 (1) | judgement | Defaults are well known. The value is the Warning default and `AddSerilog` guidance |
| dotnet-init | W | 191 | 2015 | 179 | - | judgement | Setup flow, used once per project |
| scaffold | W | 132 | 1906 | 439 | 3860 (1) | judgement | Checklist across four architectures. Its value is process, not API knowledge |
| authentication | K | 230 | 1905 | 456 | - | judgement | Policy setup is partly known, JWT basics well known |
| build-fix | W | 159 | 1750 | 411 | - | case | route-build-fix confirms it loads. Bounded fix loop |
| code-review | W | 170 | 1664 | 481 | - | case | Two routing cases. Orchestrates the MCP tools |
| tdd | W | 166 | 1398 | 395 | - | judgement | The method is well known. The MCP and Testcontainers hooks add some value |
| de-sloppify | W | 116 | 1274 | 414 | 1191 (1) | judgement | Ordered cleanup with dead-code safety checks |

## Tier 3: LOW value-add (7)

| Skill | Type | Lines | ~Tokens | Desc chars | References | Evidence | Why |
|---|---|---:|---:|---:|---:|---|---|
| modern-csharp | K | 255 | 2242 | 418 | - | judgement | Only the C# 14 `field` keyword and extension members are new |
| docker | K | 239 | 2008 | 394 | 1695 (1) | judgement | Mostly well known. Adds chiseled images and `.slnx` restore notes |
| dependency-injection | K | 181 | 1526 | 392 | - | judgement | Only keyed services is new |
| wrap-up | W | 144 | 1521 | 179 | - | judgement | Handoff template. Claude Code has built-in compaction |
| configuration | K | 197 | 1417 | 391 | - | judgement | The options pattern is well known. `ValidateOnStart` is the main extra |
| ci-cd | K | 216 | 1374 | 348 | - | judgement | Mostly well known. Adds .NET 10 pins and the format check |
| doctor | W | 140 | 1274 | 186 | - | judgement | Environment check. Low token cost, narrow use |

LOW does not mean remove. These skills are small (about 1,600 tokens each on average) and load only on a match. They carry kit conventions such as `TimeProvider` and no repository. Their only always-loaded cost is the description line.

## Evidence from the eval suite

These are the README "Does it work?" scores from the 2026-11-28 runs (23 cases, Claude Sonnet):

| Case | Skill(s) | Without | With |
|---|---|---:|---:|
| Repository pushback | ef-core | 0 | 1.0 |
| Exact EF Core 10.0.x pin | ef-core, migrate | 0.5 | 1.0 |
| MediatR licence | migrate, architecture-advisor | 0.5 | 1.0 |
| TypedResults unions | error-handling, minimal-api | 0.63 | 1.0 |
| xUnit v3 + Testcontainers | testing | 0.63 | 1.0 |
| EF Core 10 named filters | ef-core | 0.75 | 1.0 |
| Built-in OpenAPI + Scalar | openapi | 0.67–0.83 | 1.0 |

Overall the score was 0.57 without the plugin and 0.92–0.95 with it, across two full runs. The session hook is what makes skills load: without it, a skill loaded in about 2 of 36 runs.

**Security skills, scored on 2026-12-01** (full run, 26 cases, overall 0.62 without the plugin and 0.99 with it):

- resource-authorization went from 0.33 to 1.0, and rate-limiting from 0.40 to 1.0. Their HIGH rating holds.
- api-hardening scored 1.0 with and without the plugin. Current Sonnet already knows `KnownIPNetworks`, HSTS, strict CORS and body limits. Its HIGH rating is not supported by this case, so treat it as MEDIUM until a harder case shows a lift.

**No eval at all:**

- **Knowledge skills:** aspire, messaging, modular-slices (it has a routing case only), instinct-system, authentication, logging, configuration, docker, ci-cd, dependency-injection, modern-csharp, console-cli.
- **Workflow skills:** scaffold, de-sloppify, tdd, dotnet-init, doctor, wrap-up.

## Cross-skill findings

| # | Finding | Location (before the fix) | Status |
|---|---|---|---|
| 1 | A sample wired endpoints per resource with `app.MapGroup("/api/admin")...MapAdminEndpoints()`. The architecture rule and `minimal-api` both name this as the pattern to avoid. | skills/authentication/SKILL.md:123-126 | Fixed in 0.15.0. Endpoints are now protected inside their `IEndpoint`, and module-wide policies go on the module group. |
| 2 | Rate limiting was taught twice. The `resilience` sample used one global fixed window with no per-caller partitions. It never set `RejectionStatusCode` to 429, so the 503 default stayed, and it mapped an endpoint inline. | skills/resilience/SKILL.md:198-227, 373 | Fixed in 0.15.0. The section now points to `rate-limiting`. |

Checked, no conflict found:

| Topic | Result |
|---|---|
| Wolverine | None in skills, agents, templates, rules or README. One mention in `knowledge/dotnet-whats-new.md:97` says it is not recommended. CI now guards this. |
| Swashbuckle | Only in the openapi anti-pattern block and its description. |
| Repository pattern | No `IRepository` or `IUnitOfWork` anywhere. `ProductRepository.cs` appears once, in a BAD file listing. |
| `DateTime.Now` | Only in BAD examples and as a detection target. |
| Mediator / `ISender` | Only in BAD blocks, and as the opt-in MIT Mediator library with a stated reason. |
| `IEndpointGroup` | Only as BAD, or as "keep it in an existing codebase". |
| MassTransit | The v9 commercial licence is stated consistently in messaging, migrate and the packages rule. Rebus is the MIT alternative. |
| authentication vs resource-authorization | Both descriptions state the boundary. Authentication covers who the caller is; resource-authorization covers per-row checks. |
| Rate limiting ownership | `minimal-api` and `resilience` both point to `rate-limiting`. |
| Rules budget | 238/600 lines, matching CLAUDE.md. |

## Token optimisation opportunities

| Action | Where | Saves |
|---|---|---|
| Shorten the three security descriptions from about 550 to about 420 characters, keeping the trigger phrases | api-hardening, rate-limiting, resource-authorization | About 100 always-loaded tokens |
| Shorten the ef-core (509) and verify (460) descriptions | ef-core, verify | About 35 always-loaded tokens |
| Move one ef-core pattern into its existing `references/` file | ef-core (399 lines) | About 400 tokens when loaded, and room so the next edit doesn't break CI |
| Move the instinct-system storage format into its references | instinct-system | About 800 tokens when loaded |
| Leave modular-slices (about 17.6k reference tokens) and architecture-advisor (about 13.3k) alone | | Already loaded only on demand |

The realistic total is about 1,200 tokens when the affected skills load, and about 135 always-loaded tokens. That's small, so don't trade clarity for it.

## Structural scorecard

| Dimension | Score |
|---|---|
| Frontmatter (name, description) | 37/37 |
| Knowledge skills with Core Principles, Patterns, Anti-patterns, Decision Guide | 26/26 |
| Workflow skills with What, When, How, Example, Related | 11/11 |
| Within line budget (400 knowledge / 200 workflow) | 37/37 (ef-core at 399) |
| Contradicting advice between skills | 0 after the two 0.15.0 fixes (2 found) |
| Wolverine / Swashbuckle / repository / `DateTime.Now` recommended anywhere | 0 |

## Recommendations (prioritised)

1. **Find a harder case for api-hardening.** Its first case showed no lift, for example forwarded headers behind a CDN plus a load balancer, or upload limits with antiforgery on a bearer API.
2. **Add eval cases for the unmeasured HIGH skills:** messaging (Rebus vs the MassTransit licence), aspire, and resilience (Polly v8 syntax).
3. **Free some room in ef-core** before the next edit. It is at 399 of 400 lines.
4. **Trim the longest descriptions:** the three security skills, ef-core and code-review (481 characters). Keep the trigger keywords.
5. **Review the LOW skills at the next release.** Fold one into a neighbour only if an eval shows no lift; don't merge on judgement alone.
6. **Add a CI grep guard** that fails when a skill calls `Map*Endpoints()` on a per-resource group outside a BAD block. That is how finding 1 slipped in.
