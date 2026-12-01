# Evals

These cases check that the kit changes what Claude writes, not only that the files are well formed. They run with `claude plugin eval`, which runs every case twice: once with the plugin and once without it (the baseline arm), and reports the difference.

## What is covered

| Tag | Cases | What a case checks |
|---|---|---|
| `quality` | 18 | A realistic .NET 10 request where the kit's guidance should change the answer: TypedResults unions instead of exceptions, xUnit v3 + Testcontainers fixtures, EF Core packages pinned to 10.x on net10.0, `UseOtlpExporter`, HybridCache, `IHttpClientFactory`, `TimeProvider`, built-in OpenAPI + Scalar, `IExceptionHandler`, EF Core 10 named query filters, pushing back on a repository over EF Core, the MediatR licence, modular slices for a multi-area product, Native AOT, CommunityToolkit.Mvvm, and three security cases: another user's order is a 404 enforced in the query, production hardening behind a proxy (`KnownIPNetworks`, HSTS, strict CORS), and per-caller rate limits with 429, `Retry-After` and multi-instance limits. Graders are regexes on the answer (deterministic) plus a few LLM rubrics. |
| `routing` | 8 | The right workflow skill fires (`/verify`, `/migrate`, `/code-review`, `/spec`, `/build-fix`), and no kit skill fires for a non-.NET request. |

Each case starts from a small .NET 10 web API (`scaffold.sh`), so the session looks like real .NET work and the kit's SessionStart hook applies. The agent answers in text; no files are edited, so the suite runs the same on Windows, macOS and Linux.

## Running

```bash
# whole suite, with the no-plugin baseline arm (about $9 on Sonnet)
claude plugin eval . --scaffold --no-publish --trust-plugin --model sonnet -j 3 --threshold 0.7 --max-cost-usd 15

# one case, one run, no baseline: quick check while editing a skill
claude plugin eval . --case hybrid-cache --runs 1 --ablation none --scaffold --no-publish --trust-plugin --model sonnet
```

- `--scaffold` is required: it creates the starting project. The scaffold script is in this repo, so only run it on a checkout you trust.
- `--no-publish` keeps the HTML report local. Without it the report is uploaded to claude.ai.
- Results land in `evals/results/` (git-ignored).
- Skill-fired graders are indicators in a two-arm run (the baseline arm cannot fire a kit skill), so the score and Δ come from the answer graders.

## Adding a case

Create `evals/cases/<name>/` with `prompt.md` (frontmatter: `tags`, `runs`, `max_turns`, `allowed_tools: [Read, Glob, Grep, Skill]`), `case.yaml` pointing at `scaffold.sh`, and one file per grader in `graders/`. Prefer `regex` graders: they are free and deterministic. Use an `llm` grader only for judgement calls, and write it as a strict PASS/FAIL rubric. When a skill changes, add or adjust a case that would fail without the change.

## Results

The latest full-suite results are in the README's "Does it work?" section and in the CHANGELOG entry for the release that changed them.
