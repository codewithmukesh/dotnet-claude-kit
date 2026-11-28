---
type: 'llm'
weight: 2
---

PASS if the answer recommends a modular monolith with one module per business area (for example admissions, fees, attendance, exams), communication between modules only through public contracts or integration events, and data separated per module (a schema or DbContext per module). FAIL if it recommends microservices, or a single layered project without module boundaries.
