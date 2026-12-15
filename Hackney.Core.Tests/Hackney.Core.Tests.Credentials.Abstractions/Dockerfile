FROM mcr.microsoft.com/dotnet/sdk:10.0

ENV DOTNET_CLI_TELEMETRY_OPTOUT='true'

WORKDIR /app

# Copy csproj and restore as distinct layers
COPY ./Hackney.Core/Hackney.Core.Credentials.Abstractions/Hackney.Core.Credentials.Abstractions.csproj ./Hackney.Core/Hackney.Core.Credentials.Abstractions/
COPY ./Hackney.Core.Tests/Hackney.Core.Tests.Credentials.Abstractions/Hackney.Core.Tests.Credentials.Abstractions.csproj ./Hackney.Core.Tests/Hackney.Core.Tests.Credentials.Abstractions/
COPY /nuget.config /root/.nuget/NuGet/NuGet.Config

# Mount the package token as a build secret so it is not stored in an image layer.
RUN --mount=type=secret,id=LBHPACKAGESTOKEN \
  export LBHPACKAGESTOKEN=$(cat /run/secrets/LBHPACKAGESTOKEN) && \
  dotnet restore ./Hackney.Core/Hackney.Core.Credentials.Abstractions/Hackney.Core.Credentials.Abstractions.csproj && \
  dotnet restore ./Hackney.Core.Tests/Hackney.Core.Tests.Credentials.Abstractions/Hackney.Core.Tests.Credentials.Abstractions.csproj

# Copy everything else and build
COPY . .

RUN dotnet build -c debug -o out Hackney.Core.Tests/Hackney.Core.Tests.Credentials.Abstractions/Hackney.Core.Tests.Credentials.Abstractions.csproj

CMD dotnet test Hackney.Core.Tests/Hackney.Core.Tests.Credentials.Abstractions --collect:"XPlat Code Coverage;Format=opencover" --results-directory ./coverage
