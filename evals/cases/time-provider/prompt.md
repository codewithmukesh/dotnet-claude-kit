---
tags: [quality, csharp]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

In my .NET 10 app, set Order.CreatedAt when an order is created, and add a method that tells whether an order is older than 30 days. Include a unit test.
