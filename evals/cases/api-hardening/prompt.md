---
tags: [quality, security]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

We deploy this API behind nginx on a private 10.0.0.0/8 network. A React app at https://app.shop.example calls it with cookies. Harden Program.cs for production.
