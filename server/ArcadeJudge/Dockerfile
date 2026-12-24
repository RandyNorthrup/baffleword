# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
# The private Arcade verifier. Publish it first: npm run judge:publish
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb
WORKDIR /app
COPY bin/container/ ./
ENV ASPNETCORE_HTTP_PORTS=8080 DOTNET_gcServer=0
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Baffleword.ArcadeJudge.dll"]
