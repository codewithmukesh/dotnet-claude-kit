# Contributing to dotnet-agent-kit

Thank you for your interest in contributing! This guide covers how to add skills, knowledge documents, templates, and MCP improvements.

## Getting Started

1. Fork and clone the repository
2. Read the spec in `docs/dotnet-agent-kit-SPEC.md`
3. Read `CLAUDE.md` for repo development conventions
4. Check open issues for areas where help is needed

## Contribution Areas

### Skills

Skills are the core of dotnet-agent-kit. Each skill lives at `skills/<skill-name>/SKILL.md`.

**Before creating a new skill:**
- Check the [existing skills](README.md#knowledge-skills-31) to avoid overlap
- Open a [Skill Proposal](../../issues/new?template=new-skill.yml) issue for discussion
- Review the skill format in `CLAUDE.md`

**Skill requirements:**
- YAML frontmatter with `name` and `description`
- Required sections: Core Principles, Patterns, Anti-patterns, Decision Guide
- Maximum 400 lines
- Every recommendation has a "why"
- Code examples use C# 14 / .NET 10 patterns
- BAD/GOOD code comparisons in Anti-patterns section

### Knowledge Documents

Knowledge files in `knowledge/` are reference material, not skills.

- `dotnet-whats-new.md` — Updated per .NET preview/release
- `common-antipatterns.md` — Patterns Claude should never generate
- `package-recommendations.md` — Vetted NuGet packages
- `breaking-changes.md` — Migration gotchas
- `decisions/*.md` — Architecture Decision Records

**To update knowledge:**
- Open a [Knowledge Update](../../issues/new?template=new-knowledge.yml) issue
- Verify information against official Microsoft documentation
- Include links to sources

### Templates

Templates in `templates/<type>/` provide drop-in `CLAUDE.md` files for user projects, and `/dotnet-init` starts from them. Text all templates share sits between `<!-- kit:<name> -->` markers and comes from `.github/scripts/sync_templates.py`: edit it there and run the script (CI runs it with `--check`).

Each template needs:
- `CLAUDE.md` — The drop-in file with project context, skills references, commands
- `README.md` — When and how to use the template

### Workflow Skills (Orchestrators)

Claude Code merged slash commands into skills — there is no `commands/` directory. Workflow orchestrators (e.g., `/verify`, `/scaffold`) are skills at `skills/<name>/SKILL.md`; the skill name registers the slash invocation automatically.

**Workflow skill requirements:**
- YAML frontmatter with `name` and `description` (add `disable-model-invocation: true` for explicit-only invocation)
- Required sections: What, When, How, Example, Related
- Maximum 200 lines (knowledge skills get 400)
- One skill per concern — a workflow carries its methodology inline; never create a separate knowledge twin for a workflow (twins double the always-loaded description surface and cause routing collisions)
- Deep reference material that exceeds the budget goes in `skills/<name>/references/<topic>.md`, loaded on demand from SKILL.md

### Agents

Agents in `agents/` are specialist subagents. The kit keeps three (code-reviewer, build-error-resolver, refactor-cleaner). Add one only when the work needs its own context or a tool restriction; domain knowledge belongs in a skill.

**Agent requirements:**
- YAML frontmatter with `name` (matches file name) and `description` (include concrete trigger scenarios — Claude routes delegation on this)
- Optional `model:` uses tier aliases only (`fable`, `opus`, `sonnet`, `haiku`) — never pinned version IDs
- Optional `memory`, `disallowedTools`, and `isolation` fields are allowed when the agent's role calls for them (see CLAUDE.md for the schema)
- No `permissionMode`, `hooks`, or `mcpServers` in frontmatter (unsupported for plugin agents)
- Required sections: Role definition, Skill dependencies, MCP tool usage, Response patterns, Boundaries

### Rules

Rules in `.claude/rules/` are always-loaded conventions.

**Rule requirements:**
- YAML frontmatter with `alwaysApply: true` and `description`
- Maximum 100 lines (rules are always in context — every line costs tokens)
- Prescriptive DO/DON'T format with brief rationale for each rule
- All rules combined should stay under ~600 lines total (currently 8 rules, 233 lines)
- After changing a rule, regenerate the Cursor copy: `python3 .github/scripts/generate_cursor_rules.py` (CI checks it is current)

### Roslyn MCP Server

The MCP server at `mcp/CWM.RoslynNavigator/` provides semantic analysis tools.

```bash
# Build
dotnet build mcp/CWM.RoslynNavigator/CWM.RoslynNavigator.slnx

# Run tests
dotnet test mcp/CWM.RoslynNavigator/CWM.RoslynNavigator.slnx
```

**MCP contribution guidelines:**
- Tools are read-only — no code generation or modifications
- Responses are token-optimized — return paths, line numbers, and short snippets
- Add integration tests using the `TestSolutionFixture`
- Update the README with any new tool documentation

## Releasing

The kit and the CWM.RoslynNavigator MCP server share one version number (since 0.15.0). It lives in five places, and `bump_version.py` updates all of them so they cannot drift; CI fails if they disagree:

```bash
python3 .github/scripts/bump_version.py 0.16.0 --dry-run   # print the diff, write nothing
python3 .github/scripts/bump_version.py 0.16.0             # apply it
```

It sets the version in `.claude-plugin/plugin.json`, `.claude-plugin/marketplace.json` (`plugins[0].version`), `.kimi-plugin/plugin.json` and `mcp/CWM.RoslynNavigator/src/CWM.RoslynNavigator.csproj`, then moves everything under `## [Unreleased]` in `CHANGELOG.md` beneath a new `## [x.y.z] — YYYY-MM-DD` heading. It refuses an empty Unreleased section or a version that already has a heading.

Merging the bump to `main` is the release. The `Publish to NuGet` workflow publishes the navigator, tags the commit `v<version>` and creates one GitHub release for both. It signs in to NuGet.org through Trusted Publishing, so there is no API key to rotate; the policy on nuget.org names this repository, `publish-nuget.yml` and the `nuget` environment, so renaming any of them breaks publishing. A release with no navigator changes still publishes a new navigator version; that is the cost of one version line, and it keeps "kit 0.x needs navigator 0.x" simple.

Each release's CHANGELOG entry says which .NET, SDK and key package versions the content was checked against.

## Development Workflow

1. Create a feature branch from `main`
2. Make your changes following the conventions in `CLAUDE.md`
3. Ensure all validations pass:
   - Skill frontmatter is valid
   - Skill files are under 400 lines (and size budgets hold: `python3 .github/scripts/check_budgets.py`)
   - The router snippet is current: `python3 .github/scripts/generate_router_snippet.py` after adding or renaming a skill
   - The Cursor rules file is current: `python3 .github/scripts/generate_cursor_rules.py` after changing a rule
   - Doc counts match the repo: `python3 .github/scripts/check_docs_consistency.py`
   - Content freshness, when you touch a package name or a C# sample (also runs weekly in CI and opens a `content-freshness` issue): `python3 .github/scripts/check_package_freshness.py` checks that every package the content installs exists, is not deprecated and is not pinned a major behind; `python3 .github/scripts/compile_samples.py` compiles the C# blocks of the rules and curated references (mark counter-examples with `// DON'T` or `// BAD`; add files to `CURATED` in the script)
   - MCP server builds: `dotnet build mcp/CWM.RoslynNavigator/CWM.RoslynNavigator.slnx`
   - MCP tests pass: `dotnet test mcp/CWM.RoslynNavigator/tests/CWM.RoslynNavigator.Tests.csproj`
   - Code formatting: `dotnet format --verify-no-changes`
4. Open a pull request with a clear description of changes

## Code of Conduct

Be kind, be constructive. We're building tools to make .NET development better for everyone.

## Architecture Decision Records

For significant decisions about defaults or patterns, create an ADR:

1. Copy `knowledge/decisions/template.md`
2. Number it sequentially (e.g., `005-your-decision.md`)
3. Fill in Context, Decision, and Consequences
4. Submit as part of your PR

## Questions?

Open an issue or start a discussion. We're happy to help contributors get started.
