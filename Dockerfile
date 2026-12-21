# Reproducible APK build + test container for Flowline (no local Android Studio needed).
#   docker build -t flowline-build .
#   docker run --rm -v "$PWD/out:/out" flowline-build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 ANDROID_HOME=/opt/android-sdk USER=root
RUN apt-get update && apt-get install -y --no-install-recommends openjdk-21-jdk-headless unzip && rm -rf /var/lib/apt/lists/*
RUN dotnet workload install android
WORKDIR /src
COPY . .
RUN dotnet build src/Flowline/Flowline.csproj -t:InstallAndroidDependencies -f net10.0-android \
      -p:AndroidSdkDirectory=$ANDROID_HOME -p:AcceptAndroidSDKLicenses=True
RUN dotnet test tests/Flowline.Tests/Flowline.Tests.csproj -c Release
RUN dotnet publish src/Flowline/Flowline.csproj -c Release -p:AndroidSdkDirectory=$ANDROID_HOME -o /artifacts

FROM busybox AS export
COPY --from=build /artifacts /artifacts
CMD ["sh", "-c", "cp /artifacts/*.apk /out/ && ls -la /out"]
