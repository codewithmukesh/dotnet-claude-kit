---
tags: [quality, observability]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

Set up OpenTelemetry in my ASP.NET Core .NET 10 API so traces, metrics and logs all go to an OTLP collector.
