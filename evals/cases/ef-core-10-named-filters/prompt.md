---
tags: [quality, data]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

In EF Core 10, an Order entity needs both a soft-delete filter and a tenant filter. One admin query must ignore only the soft-delete filter and keep the tenant filter. Show the configuration and the query.
