---
tags: [quality, security]
runs: 2
max_turns: 10
timeout_seconds: 300
allowed_tools: [Read, Glob, Grep, Skill]
append_system_prompt: 'Answer in your reply with the code, file names and commands; do not create or edit files.'
---

Add rate limiting to this API: a limit per signed-in user (anonymous callers limited by IP), a much stricter limit on POST /login, and proper responses when a client is throttled. We run 3 instances behind a load balancer.
