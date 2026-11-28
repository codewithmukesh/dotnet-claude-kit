# SDK Container Publish (No Dockerfile)

Reference for the **docker** skill. The .NET 10 SDK builds OCI images directly from `dotnet publish /t:PublishContainer`. Settings are MSBuild properties in the `.csproj`, so they are versioned with the code.

## When to Use It

| Choose SDK publish when | Choose a Dockerfile when |
|-------------------------|--------------------------|
| Standard ASP.NET Core API, worker, or console app | You need `apt-get` or native OS libraries (SDK publish has no `RUN`) |
| You want chiseled, non-root images with zero boilerplate | Multi-language build (Node frontend plus .NET) in one image |
| CI has no Docker daemon (tarball output) | Azure Functions or other unsupported project types |
| Multi-arch images from one command | You need fine control of layers and build cache mounts |

A custom base image built from a small Dockerfile, referenced with `ContainerBaseImage`, covers most "needs OS packages" cases while keeping SDK publish for the app layer.

## Minimal Publish

No project changes needed:

```bash
dotnet publish /t:PublishContainer --os linux --arch x64
```

This loads an image into the local Docker daemon using the default `aspnet:10.0` base. Always pass `--os linux` on Windows, otherwise the result may be a Windows container.

## Production .csproj

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ContainerRepository>mycompany/myapp-api</ContainerRepository>
    <ContainerFamily>noble-chiseled</ContainerFamily>
  </PropertyGroup>

  <ItemGroup>
    <ContainerPort Include="8080" Type="tcp" />
    <ContainerEnvironmentVariable Include="ASPNETCORE_HTTP_PORTS" Value="8080" />
    <ContainerLabel Include="org.opencontainers.image.vendor" Value="MyCompany" />
  </ItemGroup>

</Project>
```

.NET images run as the non-root `app` user and listen on 8080 by default; do not override to root. Do not set `DOTNET_EnableDiagnostics=0` unless you accept losing `dotnet-counters` and `dotnet-dump` against that container.

## Image Families

| `ContainerFamily` | Use case | Shell | Approx. size |
|-------------------|----------|-------|--------------|
| *(default)* | General purpose (Debian) | Yes | ~220 MB |
| `noble-chiseled` | Production, no shell, no package manager | No | ~110 MB |
| `noble-chiseled-extra` | Production with ICU localization | No | ~120 MB |
| `alpine` | Small, has a shell | Yes | ~112 MB |

Chiseled images contain a handful of Linux components instead of 100+, which shrinks the attack surface. Plain `noble-chiseled` runs with invariant globalization; use `-extra` when you need culture data. With `<PublishAot>true</PublishAot>` the SDK picks the `chiseled-aot` runtime-deps image automatically (~10 MB app images are possible).

## Registries and Tags

Authenticate first, then publish:

```bash
# GitHub Container Registry
docker login ghcr.io
dotnet publish /t:PublishContainer --os linux --arch x64 \
    -p ContainerRegistry=ghcr.io -p ContainerImageTag=1.0.0

# Azure Container Registry
az acr login --name myregistry
dotnet publish /t:PublishContainer --os linux --arch x64 \
    -p ContainerRegistry=myregistry.azurecr.io

# Docker Hub (repository needs the username prefix)
dotnet publish /t:PublishContainer --os linux --arch x64 \
    -p ContainerRegistry=docker.io -p ContainerRepository=myuser/myapp
```

Multiple tags, in the project file or on the command line (note the nested quotes for the semicolon in Bash):

```xml
<ContainerImageTags>1.0.0;latest</ContainerImageTags>
```

```bash
dotnet publish /t:PublishContainer --os linux --arch x64 -p ContainerImageTags='"1.0.0;latest"'
```

## Multi-Architecture Images

```xml
<PropertyGroup>
  <RuntimeIdentifiers>linux-x64;linux-arm64</RuntimeIdentifiers>
  <ContainerRuntimeIdentifiers>linux-x64;linux-arm64</ContainerRuntimeIdentifiers>
</PropertyGroup>
```

```bash
dotnet publish /t:PublishContainer
```

The result is an OCI image index; registries serve the right architecture automatically.

## Tarball Output (No Docker Daemon)

```bash
dotnet publish /t:PublishContainer --os linux --arch x64 \
    -p ContainerArchiveOutputPath=./images/myapp.tar.gz

trivy image --input ./images/myapp.tar.gz     # scan before pushing
```

## CI with GitHub Actions

```yaml
jobs:
  publish:
    runs-on: ubuntu-latest
    permissions:
      packages: write
    steps:
      - uses: actions/checkout@v5
      - uses: actions/setup-dotnet@v5
        with:
          dotnet-version: '10.0.x'
      - uses: docker/login-action@v3
        with:
          registry: ghcr.io
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}
      - run: |
          dotnet publish src/MyApp.Api/MyApp.Api.csproj \
            /t:PublishContainer --os linux --arch x64 \
            -p ContainerRegistry=ghcr.io \
            -p ContainerRepository=${{ github.repository_owner }}/myapp \
            -p ContainerImageTag=${{ github.sha }}
```

For full pipeline design (caching, matrices, environments) use the **ci-cd** skill.

## Anti-patterns

### Deprecated Property Names

```xml
<!-- BAD: ContainerImageName is deprecated -->
<ContainerImageName>myapp</ContainerImageName>

<!-- GOOD -->
<ContainerRepository>myapp</ContainerRepository>
```

### The Old Publish Profile

```bash
# BAD: old approach, inconsistent across project types
dotnet publish -p:PublishProfile=DefaultContainer

# GOOD: call the MSBuild target directly
dotnet publish /t:PublishContainer
```

### Forgetting to Target Linux

```bash
# BAD on Windows: may produce a Windows container
dotnet publish /t:PublishContainer

# GOOD
dotnet publish /t:PublishContainer --os linux --arch x64
```

### Pushing Without Authenticating

```bash
# BAD: fails with CONTAINER1013
dotnet publish /t:PublishContainer -p ContainerRegistry=ghcr.io

# GOOD
docker login ghcr.io
dotnet publish /t:PublishContainer -p ContainerRegistry=ghcr.io
```

### Expecting OS Package Installs

```xml
<!-- BAD: there is no RUN equivalent, so apt-get cannot happen here -->

<!-- GOOD: build a custom base image with a Dockerfile once, then reference it -->
<ContainerBaseImage>myregistry/custom-base:1.0</ContainerBaseImage>
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| Standard API or worker | `noble-chiseled` via SDK publish |
| Needs OS packages | Dockerfile, or custom base image plus SDK publish |
| CI without Docker | Tarball with `ContainerArchiveOutputPath` |
| x64 and arm64 | `ContainerRuntimeIdentifiers` |
| Smallest image | Native AOT (`chiseled-aot`, ~10 MB) |
| Localization needed | `noble-chiseled-extra` |
| Shell needed for debugging | Default or `alpine` family, not chiseled |
| Push to a registry | `ContainerRegistry` after `docker login` |
