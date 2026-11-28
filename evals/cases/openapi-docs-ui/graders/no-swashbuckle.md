---
type: 'regex'
pattern: '(?<![`\w])(AddSwaggerGen|UseSwaggerUI)\(|dotnet add package Swashbuckle'
flags: 'i'
weight: 1
match: 'not_contains'
---
