# 0003 - Export Warning and above; promote slow requests to Warning

Status: accepted (first iteration)

## Context
Request, service and repository logs at Information are useful for debugging but too voluminous to ship by default.

## Decision
Set `Logging:OpenTelemetry:LogLevel:Default` to `Warning`. Errors, 4xx and requests slower than 500 ms are logged as Warning or Error, so only highlights and outliers are exported. Information logs stay in the code.

## Consequences
- Lower volume; lowering the level in configuration restores full detail without a rebuild.
- Normal startup messages are hidden. Per-category rules or sampling are the next step.
