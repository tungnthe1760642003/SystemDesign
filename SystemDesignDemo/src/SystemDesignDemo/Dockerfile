# --- Stage 1: Build ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS builder
WORKDIR /app

# Restore dependencies
COPY src/SystemDesignDemo/SystemDesignDemo.csproj ./src/SystemDesignDemo/
RUN dotnet restore ./src/SystemDesignDemo/SystemDesignDemo.csproj

# Copy source and publish
COPY src/SystemDesignDemo/ ./src/SystemDesignDemo/
RUN dotnet publish ./src/SystemDesignDemo/SystemDesignDemo.csproj -c Release -o /out

# --- Stage 2: Runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=builder /out ./

# Expose Kestrel port
EXPOSE 3000

# Start production API
CMD ["dotnet", "SystemDesignDemo.dll"]
