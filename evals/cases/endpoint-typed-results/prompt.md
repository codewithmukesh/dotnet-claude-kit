---
tags: [quality, web]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

Add an endpoint to my ASP.NET Core .NET 10 API that cancels an order: POST /orders/{id}/cancel. It should return 404 when the order does not exist and 409 when it is already cancelled. Orders are stored with EF Core.
