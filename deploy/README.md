# Deployment

## Docker

Build from the repository root (the build needs `Directory.Packages.props`):

```
docker build -f deploy/docker/Dockerfile -t refacto-dotnet:local .
docker run --rm -p 8080:8080 refacto-dotnet:local
```

The API listens on plain HTTP port 8080. Try `POST http://localhost:8080/orders/1/processOrder`.

## Helm

```
helm lint deploy/helm/refacto-dotnet
helm upgrade --install refacto deploy/helm/refacto-dotnet \
  --set image.repository=<registry>/refacto-dotnet --set image.tag=<tag> \
  --set otel.endpoint=http://otel-collector:4317
```

Set `ingress.enabled=true` and `ingress.host` to expose it. The chart uses TCP probes because the API has no health endpoint yet. The data store is EF InMemory, so keep `replicaCount` at 1: replicas would not share data.
