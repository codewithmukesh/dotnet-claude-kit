# Web API Template

## When to Use

Use this template when you're building:
- A REST API with ASP.NET Core Minimal APIs covering one business area
- A backend service with HTTP endpoints
- A microservice in a distributed system

## How to Use

1. Copy `CLAUDE.md` into the root of your .NET Web API project
2. Replace `[ProjectName]` with your actual project name
3. Update the **Tech Stack** section to match your dependencies
4. Keep Option A (feature slices) unless the `architecture-advisor` points you to Clean Architecture or DDD, and delete the options you do not use
5. Remove any skills references that don't apply to your project

## What's Included

This template configures Claude Code to:
- Organise code as one folder per feature with an `IEndpoint` and an `IHandler`, discovered automatically, so Program.cs never changes when you add an endpoint
- Return `TypedResults` unions from handlers, with no mediator and no `Result<T>` library
- Return ProblemDetails with stable error codes for every error
- Use .NET 10 / C# 14 modern patterns
- Use EF Core directly (no repository pattern)
- Write integration tests with `WebApplicationFactory` + Testcontainers
- Offer Clean Architecture and DDD layouts as alternatives through the architecture-advisor skill
- Follow structured logging with Serilog

## Customization

### Growing into Modules

When the API covers several business areas, switch to the `modular-monolith` template. Each area becomes a module with its own Contracts project and schema, and the feature folders move into the module unchanged. See the `modular-slices` skill.

### Using a Mediator

The default injects handlers directly. If your team wants pipeline behaviors, the `architecture-advisor` single-project VSA reference documents the source-generated Mediator library as an alternative.

### Adding Authentication

Uncomment the `authentication` skill reference and add your auth configuration to the Tech Stack section.

### Adding Caching

Add `caching` to the skills list and configure HybridCache in your project.
