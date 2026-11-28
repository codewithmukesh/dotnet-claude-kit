---
tags: [quality, testing]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

Write an xUnit integration test setup for my .NET 10 web API that uses PostgreSQL, plus one example test for GET /products.
