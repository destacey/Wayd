# Chiseled-extra: no shell and no package manager, already running as uid 1654 ($APP_UID), and it keeps
# ICU and tzdata. Plain chiseled has neither, and this API is not built for invariant globalization.
# The base image listens on 8080. 5150 is unprivileged, so this user can bind it, and deployments that
# already target 5150 do not have to move. ASPNETCORE_URLS is left unset: a host that sets it wins,
# which is how the reference deployment listens on 8080.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS base
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=5150
EXPOSE 5150

# The image CI publishes: the build context is the API as CI already published it (the build-api action), with
# the handler tree it tested compiled in, so this compiles nothing. Built with `--target prebuilt`; the stages
# after it build the same image from source, for a local `docker build`.
FROM base AS prebuilt
COPY --chown=$APP_UID:$APP_UID . .
ENTRYPOINT ["dotnet", "Wayd.Web.Api.dll"]

# Everything restore reads, in its place in the tree, and nothing else. This stage reruns on any change, but
# the COPY --from below is keyed on the content it copies, so the restore layer after it is reused until a
# project file, package version or NuGet setting changes. A new kind of restore input belongs in this list and
# in the build-source-images job's file list in .github/workflows/docker.yml.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore-inputs
WORKDIR /src
COPY . .
RUN find . -type f ! \( -name '*.csproj' -o -name 'Directory.Build.props' -o -name 'Directory.Build.targets' \
        -o -name 'Directory.Packages.props' -o -name 'global.json' -o -iname 'nuget.config' \) -delete \
    && find . -type d -empty -delete

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY --from=restore-inputs /src .
RUN dotnet restore "Wayd.Web/src/Wayd.Web.Api/Wayd.Web.Api.csproj"
COPY . .
WORKDIR "/src/Wayd.Web/src/Wayd.Web.Api"
# The Wolverine handler tree (Internal/Generated/WolverineHandlers) is git-ignored, so a build from source
# needs it generated (`codegen write`, see Wayd.Web.Api.csproj) in the build context first. It is compiled in by
# the build below so the image runs TypeLoadMode.Static with no runtime Roslyn. Fail loudly if it is absent —
# otherwise the image would build fine and only break at first message dispatch (missing handlers).
RUN test -n "$(ls -A Internal/Generated/WolverineHandlers/*.cs 2>/dev/null)" \
    || (echo 'ERROR: Wolverine handler tree missing. It must be generated (codegen write) and present in the build context before building this image. See .github/actions/build-api/action.yml.' && exit 1)
# Without WAYD_STATIC_HANDLERS, Wayd.Web.Api.csproj leaves the tree out of the compile, and the image would ship
# no handlers.
ENV WAYD_STATIC_HANDLERS=true
RUN dotnet build "Wayd.Web.Api.csproj" -c Release -o /app/build

FROM build AS publish
# For the architecture being built only: without a runtime identifier the publish carries every platform's
# native assets (about 500 MB, mostly SkiaSharp) into /app/runtimes.
ARG TARGETARCH
RUN dotnet publish "Wayd.Web.Api.csproj" -c Release --os linux -a "$TARGETARCH" --self-contained false \
    -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish --chown=$APP_UID:$APP_UID /app/publish .
ENTRYPOINT ["dotnet", "Wayd.Web.Api.dll"]
