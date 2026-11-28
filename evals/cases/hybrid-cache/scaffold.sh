#!/usr/bin/env bash
# A small .NET 10 web API so the session looks like real .NET work.
set -euo pipefail
mkdir -p src/Shop.Api
cat > Shop.slnx <<'EOF'
<Solution>
  <Project Path="src/Shop.Api/Shop.Api.csproj" />
</Solution>
EOF
cat > src/Shop.Api/Shop.Api.csproj <<'EOF'
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
EOF
cat > src/Shop.Api/Program.cs <<'EOF'
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapGet("/health", () => "ok");
app.Run();
EOF
