---
tags: [quality, security]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

Add GET /orders/{id} and DELETE /orders/{id} to this API. Every order belongs to the user who placed it, and JWT bearer auth is already set up. Show the handlers and the integration tests that prove the access rules.
