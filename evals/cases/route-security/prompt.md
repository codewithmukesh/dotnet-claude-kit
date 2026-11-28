---
tags: [routing]
runs: 1
max_turns: 4
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

Scan this .NET solution for hardcoded secrets and vulnerable NuGet packages.
