---
tags: [quality, data]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

My project targets net10.0. Give me the exact dotnet CLI commands to add EF Core with PostgreSQL and the design-time tools.
