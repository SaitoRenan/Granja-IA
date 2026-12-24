# Granja IA no Claude Desktop

Este programa é um servidor MCP: ele deixa o Claude Desktop consultar a granja de demonstração. São as mesmas
ferramentas de leitura do copiloto do painel. Ele não grava nada e não precisa de chave de API.

## Ligar (Windows)

1. Compile uma vez, em uma pasta fora do projeto. No Prompt de Comando, dentro da pasta do projeto:

   ```bat
   "%USERPROFILE%\.dotnet\dotnet.exe" publish src\Granja.Mcp -c Release -o "%LOCALAPPDATA%\GranjaIA\mcp"
   ```

2. Ligue a API, que é de onde vêm os dados, e deixe a janela aberta:

   ```bat
   "%USERPROFILE%\.dotnet\dotnet.exe" run --project src\Granja.Api
   ```

3. No Claude Desktop, abra Configurações, Desenvolvedor, Editar configuração. No arquivo
   `claude_desktop_config.json`, coloque o trecho abaixo e troque `SEU_USUARIO` pelo nome da sua pasta em
   `C:\Users` (é o que `echo %USERPROFILE%` mostra). As barras são duplas porque o arquivo é JSON.

   ```json
   {
     "mcpServers": {
       "granja-ia": {
         "command": "C:\\Users\\SEU_USUARIO\\.dotnet\\dotnet.exe",
         "args": ["C:\\Users\\SEU_USUARIO\\AppData\\Local\\GranjaIA\\mcp\\Granja.Mcp.dll"],
         "env": { "GRANJA_URL": "http://localhost:5090" }
       }
     }
   }
   ```

4. Feche o Claude Desktop de verdade (ícone perto do relógio, Sair) e abra de novo. Pergunte: "como está a granja
   hoje?".

## Se não funcionar

- "A Granja IA está desligada": a API do passo 2 não está rodando, ou está em outra porta. A porta fica em
  `GRANJA_URL`.
- As ferramentas não aparecem: confira os dois caminhos do passo 3. O log fica em `%APPDATA%\Claude\logs`.
