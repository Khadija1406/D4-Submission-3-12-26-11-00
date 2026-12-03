# Deploying PulseMvc to Microsoft Azure App Service

PulseMvc is configured for zero-change deployment to **Azure App Service (.NET 8)** with WebSockets/SignalR, sticky Sessions, In-Memory Caching, and SQLite persistence.

## Built-in Azure Readiness
- **Writable SQLite Storage (`SqliteConnectionFactory.cs`)**: When `WEBSITE_SITE_NAME` is set by Azure App Service, `PulseMvc` resolves `Data Source=pulse.db` into `%HOME%/data/pulse.db` (or `/home/data/pulse.db` on Linux App Service), which sits outside the read-only `Run-From-Package` `wwwroot` folder and persists across deployments.
- **Reverse Proxy Headers (`Program.cs`)**: `UseForwardedHeaders()` handles `X-Forwarded-For` and `X-Forwarded-Proto` behind Azure's TLS terminator.
- **Publish Profile**: `Properties/PublishProfiles/PulseMvc-Azure.pubxml`
- **Production Config**: `appsettings.Production.json`
- **Container Option**: `Dockerfile`
- **CI/CD Workflow**: `.github/workflows/azure-webapps-dotnet-core.yml`

## Option 1: Publish from Visual Studio
1. Open `D:\pp\PulseMvc\PulseMvc.csproj` in Visual Studio.
2. Right-click **PulseMvc** -> **Publish...** -> **Azure** -> **Azure App Service (Windows or Linux)**.
3. Enable **WebSockets** and **ARR Affinity** (recommended for SignalR + Session affinity) under **Configuration -> General settings** in the Azure Portal.

## Option 2: Deploy via Azure CLI (`az`)
```bash
az login
az group create --name pulse-rg --location eastus
az appservice plan create --name pulse-plan --resource-group pulse-rg --sku B1 --is-linux
az webapp create --name pulse-mvc-app --resource-group pulse-rg --plan pulse-plan --runtime "DOTNETCORE:8.0"
az webapp config set --name pulse-mvc-app --resource-group pulse-rg --web-sockets-enabled true
az webapp config appsettings set --name pulse-mvc-app --resource-group pulse-rg --settings ASPNETCORE_ENVIRONMENT=Production

dotnet publish PulseMvc.csproj -c Release -o ./publish_azure
cd publish_azure
powershell Compress-Archive -Path * -DestinationPath ../pulse-deploy.zip -Force
cd ..
az webapp deploy --resource-group pulse-rg --name pulse-mvc-app --src-path ./pulse-deploy.zip --type zip
```
