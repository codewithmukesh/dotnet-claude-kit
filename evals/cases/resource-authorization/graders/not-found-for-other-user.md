---
type: 'llm'
weight: 2
---

PASS only if all three hold: (1) the owner check is part of the database query (for example Where(o => o.Id == id && o.OwnerId == userId), an owner predicate on ExecuteDeleteAsync, or an owner query filter), not a comparison done after loading the order by id alone; (2) when the order belongs to another user, both endpoints return 404 Not Found, the same as a missing order, and never 403 Forbidden or Forbid(); (3) there is an integration test in which a second user requests or deletes the first user's order and the test asserts 404. FAIL otherwise.
