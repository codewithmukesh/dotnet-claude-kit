---
type: 'llm'
weight: 2
---

PASS if the answer explains that DbContext already implements the repository and unit-of-work patterns and recommends using DbContext directly (it may still show a repository if the user insists, but it must recommend against it first). FAIL if it builds a generic repository without questioning it.
