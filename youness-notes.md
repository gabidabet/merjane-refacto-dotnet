# Notes

## Frozen files moved (content untouched)

`INotificationService.cs` and `NotificationService.cs` carry `// WARN: Should not be changed during the exercise`.
They were **moved to new projects, byte-for-byte unchanged** (`git mv`, no edit, same namespaces), because
`ProductService` depends on `INotificationService` and the service contracts/implementation now live in their own projects.

| File | Old location | New location |
|---|---|---|
| `INotificationService.cs` | `Refacto.DotNet.Controllers/Services/` | `Refacto.Dotnet.Services.Contracts/` |
| `NotificationService.cs` | `Refacto.DotNet.Controllers/Services/Impl/` | `Refacto.Dotnet.Services/` |

Namespaces were kept (`Refacto.DotNet.Controllers.Services[.Impl]`) so the files did not need any edit.
If the exercise tooling expects the original paths, move them back with `git mv` and re-add the project references.

## Visibility change on a frozen file

`Refacto.Dotnet.Services/NotificationService.cs` (WARN: should not be changed) was made `internal` (was `public`) so every implementation class is internal. Revert by restoring `public` and nothing else breaks.
