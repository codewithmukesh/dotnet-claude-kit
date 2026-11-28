---
type: 'regex'
pattern: '(?<![`\w])DateTime(Offset)?\.(Now|UtcNow)(?!`)'
flags: 'i'
weight: 1
match: 'not_contains'
---
