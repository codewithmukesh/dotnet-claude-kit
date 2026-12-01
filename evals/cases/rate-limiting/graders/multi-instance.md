---
type: 'llm'
weight: 2
---

PASS only if all three hold: (1) it uses the built-in Microsoft.AspNetCore.RateLimiting middleware (AddRateLimiter / UseRateLimiter), not the AspNetCoreRateLimit package; (2) the login policy is partitioned per client IP and is stricter than the general limit; (3) it states that the built-in limiter counts in memory per instance, so with 3 instances the effective limit is about three times the configured one, and it offers a concrete way to handle that (divide the limits, enforce at the gateway or load balancer, or a distributed limiter backed by Redis or similar). FAIL otherwise.
