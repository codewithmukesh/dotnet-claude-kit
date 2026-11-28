---
alwaysApply: true
description: >
  Enforces TypedResults unions for expected HTTP failures, ProblemDetails with
  stable error codes, and boundary-only exception handling in .NET projects.
---

# Error Handling Rules

## Expected Failures Are Return Values

- **DO** return a `TypedResults` union from HTTP handlers: `Results<Created<OrderResponse>, ProblemHttpResult>`.
  Rationale: The compiler checks every return, and OpenAPI documents each status code without `.Produces()` calls. No mapping layer and no Result library.

- **DON'T** throw for predictable failures (not found, conflict, broken business rule). Return `Problems.NotFound()`, `Problems.Conflict(code, detail)` or `Problems.RuleBroken(code, detail)`.
  Rationale: Exceptions hide control flow and are expensive; a returned result is visible in the signature.

- **DO** use `Result<T>` for expected failures in code that is not an HTTP handler (shared domain services, background processing, libraries).
  Rationale: Those callers cannot consume HTTP result types, but still need failures in the type system.

## ProblemDetails for HTTP Responses

- **DO** return ProblemDetails (RFC 9457) for all HTTP error responses.
  Rationale: Industry standard format that clients can parse consistently across endpoints.

- **DO** put a stable `code` extension on every ProblemDetails: `<module>.<reason>` in kebab case for business errors (`orders.already-cancelled`), a general code per status otherwise (`not-found`, `validation-failed`).
  Rationale: Clients switch on codes; detail text can change and be translated.

- **DON'T** return bare strings or ad-hoc JSON for errors.
  Rationale: Inconsistent error shapes break client error handling and make debugging harder.

## Exception Handling Boundaries

- **DO** verify `app.UseExceptionHandler()` + `IExceptionHandler` (or inline handler) exists in Program.cs for EVERY web project. If missing, scaffold it immediately.
  Rationale: Without a global handler, unhandled exceptions leak stack traces in production.

- **DON'T** catch bare `Exception` unless at the application boundary (middleware/top-level handler).
  Rationale: Broad catches swallow bugs silently. Only the outermost layer should catch everything.

- **DON'T** catch and rethrow without adding context. Either handle it or let it propagate.
  Rationale: Catch-and-rethrow without value destroys stack traces and adds noise.

## Boundary Validation

- **DO** validate at system boundaries: API input, external service responses, file/config data.
  Rationale: Bad data should be rejected at the edge before it corrupts internal state.

- **DON'T** defensively validate inside internal/private methods.
  Rationale: Internal code should trust validated data. Double-validation adds noise without safety.
