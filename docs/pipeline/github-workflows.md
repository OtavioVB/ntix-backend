# Pipeline `CI` (`.github/workflows/github-workflows.yml`)

Esteira principal do ntix-backend: compila a API, roda os testes, faz a análise estática e implanta a API e o frontend na VPS.

## Gatilhos

- `push` na `main`.
- `pull_request` para a `main`.
- `workflow_dispatch` (disparo manual).

Permissão do workflow: `contents: read`. Versões: .NET `10.0.x`, Node `24` (`NODE_VERSION`).

## Jobs

### `build` (Compilar a solução)

- **Objetivo:** compilar `ntix.slnx` em Release.
- **Gatilho:** os gatilhos acima.
- **Entradas:** nenhuma (usa `DOTNET_VERSION`, `BUILD_CONFIGURATION`).
- **Falha quando:** a solução não compila.
- **Reproduzir:** `dotnet build ntix.slnx --configuration Release`

### `unit-tests` (Rodar testes unitários)

- **Objetivo:** rodar os testes unitários do .NET.
- **Gatilho:** após `build`. Ambiente `Staging`.
- **Entradas:** nenhuma.
- **Falha quando:** algum teste unitário falha.
- **Reproduzir:** `dotnet test tsts/UnitTests/UnitTests.csproj --configuration Release`

### `integrated-tests` (Rodar testes integrados)

- **Objetivo:** rodar os testes integrados contra PostgreSQL 18.
- **Gatilho:** após `build`. Ambiente `Staging`.
- **Entradas:** segredo `POSTGRES_PASSWORD`. Serviço `postgresql` (imagem `postgres:18.1-alpine`) em `localhost:5432`.
- **Falha quando:** algum teste integrado falha ou o banco não sobe.
- **Reproduzir:** subir PostgreSQL 18 local (WSL) com usuário `ntix` e banco `ntix`, depois:
  `dotnet test tsts/IntegratedTests/IntegratedTests.csproj --configuration Release` com `PostgreSqlConfiguration__ConnectionString` apontando para o banco.

### `static-analysis` (Análise estática)

- **Objetivo:** análise estática e cobertura (SonarQube Cloud), via `static-analysis.yml`.
- **Gatilho:** após `unit-tests` e `integrated-tests`.
- **Entradas:** segredos `POSTGRES_PASSWORD` e `SONAR_TOKEN`.
- **Falha quando:** a análise do SonarScanner falha.
- **Reproduzir:** ver `.github/workflows/static-analysis.yml` (não alterado nesta entrega; sem página própria em `docs/pipeline/`).

### `functional-tests` (Rodar testes funcionais)

- **Objetivo:** rodar os testes funcionais contra PostgreSQL 18.
- **Gatilho:** após `static-analysis`. Ambiente `Staging`.
- **Entradas:** segredo `POSTGRES_PASSWORD`.
- **Falha quando:** algum cenário funcional falha.
- **Reproduzir:** `dotnet test tsts/FunctionalTests/FunctionalTests.csproj --configuration Release` com o banco local.

### `verificar-sourcemap-producao` (Verificar sourcemap do frontend)

- **Objetivo:** garantir que o build do frontend não publica sourcemap. Sourcemap publicado expõe o código-fonte (RQ#0001, item 5 de segurança). Bloqueia o `deploy-web`.
- **Gatilho:** `push` e `pull_request` na `main` (roda em paralelo a `build`, sem `needs`). Sem ambiente e sem segredos.
- **Entradas:** Node `24` (`NODE_VERSION`), `web/package-lock.json`. Nenhum segredo.
- **Passos:**
  - `Instalar as dependências do frontend`: `npm ci` em `web/`.
  - `Compilar o frontend de produção e verificar sourcemap`: `node node_modules/vite/bin/vite.js build && node scripts/check-no-sourcemap.mjs dist`. Falha se houver arquivo `.map` ou `sourceMappingURL` em `web/dist`. O binário do Vite (8.3.5) vem do `web/package-lock.json` pelo `npm ci`; sem `npx`.
  - `Compilar a demonstração e verificar sourcemap`: `node node_modules/vite/bin/vite.js build --mode demo --outDir dist-demo --emptyOutDir && node scripts/check-no-sourcemap.mjs dist-demo`.
- **Falha quando:** o build gera `.map` ou `sourceMappingURL` em JS ou CSS, ou quando `vite build` falha.
- **Reproduzir:**
  ```
  cd web
  npm ci
  node node_modules/vite/bin/vite.js build && node scripts/check-no-sourcemap.mjs dist
  node node_modules/vite/bin/vite.js build --mode demo --outDir dist-demo --emptyOutDir && node scripts/check-no-sourcemap.mjs dist-demo
  ```
- **Observação:** esse job roda `vite build` direto, sem o `tsc --noEmit` do `npm run build`. A checagem de tipos continua no `npm run build` feito na VPS e no `npm run typecheck` local.

### `deploy` (Implantar na VPS)

- **Objetivo:** construir e subir a imagem da API (`src/WebApi/Dockerfile`), enviar `devops/`, `data/` e `gateway/`, subir os serviços com Docker Compose e aplicar o gateway (Nginx).
- **Gatilho:** após `functional-tests`, somente em `push` na `main`. Ambiente `Production`, `concurrency: deploy-vps`.
- **Entradas:** segredos `VPS_HOST`, `VPS_PORT` (opcional, padrão 22), `VPS_USER`, `VPS_SSH_PRIVATE_KEY`, `VPS_KNOWN_HOSTS`, `VPS_POSTGRES_PASSWORD`, `VPS_PASSWORD_PRIVATE_KEY`, `VPS_PAYMENT_CREDENTIAL_ENCRYPTION_KEY`, `VPS_JWT_SIGNING_KEY`, `VPS_PGADMIN_EMAIL`, `VPS_PGADMIN_PASSWORD`, `VPS_PGADMIN_DATABASE_PASSWORD`, `VPS_PGADMIN_ALLOWED_IPS`.
- **Falha quando:** SSH, build da imagem, subida dos contêineres ou a verificação da API (`api.ntix.com.br/openapi/v1.json`) e do PgAdmin falham.
- **Reproduzir:** não reproduzível localmente sem a VPS. Build da imagem: `docker buildx build --file src/WebApi/Dockerfile --tag ntix-webapi:local .`

### `deploy-web` (Implantar o frontend na VPS)

- **Objetivo:** publicar o frontend de produção (`ntix.com.br` e `produtores.ntix.com.br`) e o de demonstração (`demo.ntix.com.br`) na VPS.
- **Gatilho:** `needs: [functional-tests, verificar-sourcemap-producao]`. Só roda se os dois passarem. Somente em `push` na `main`. Ambiente `Production`, `concurrency: deploy-vps-web`.
- **Entradas:** segredos de SSH (`VPS_HOST`, `VPS_PORT`, `VPS_USER`, `VPS_SSH_PRIVATE_KEY`, `VPS_KNOWN_HOSTS`). Variável `DEPLOY_PATH=ntix-web`.
- **Passos:**
  - `Enviar o frontend e a configuração do gateway`: envia `web`, `devops/vps` e `gateway`.
  - `Instalar as dependências, gerar o build e publicar`: `devops/vps/deploy-web.sh` roda `npm ci`, `npm run build` e `npm run build:demo` na VPS e só publica se os dois passarem.
  - `Aplicar a configuração do gateway`.
  - `Verificar o frontend`: `curl` em `ntix.com.br`, `produtores.ntix.com.br` e `demo.ntix.com.br`.
  - `Verificar sourcemap publicado`: no servidor, lê o HTML de cada host, extrai os `/assets/*.js` e `*.css` e falha se algum tiver `sourceMappingURL` ou se `<arquivo>.map` responder 200. Conecta em `127.0.0.1:443` pelo nome do host (`--connect-to`).
- **Falha quando:** o build na VPS falha, a publicação falha, ou o sourcemap aparece em algum host.
- **Reproduzir o build:** `cd web && npm ci && npm run build && npm run build:demo`. Conferir: `npm run check:sourcemap` e `node scripts/check-no-sourcemap.mjs dist-demo`.
- **Reproduzir a conferência publicada:** pelo servidor, `curl -s https://ntix.com.br/` e, para cada `/assets/*.js`, `grep sourceMappingURL` e `curl -o /dev/null -w '%{http_code}' <ativo>.map`, que deve dar diferente de 200.

## Segredos

Nomes apenas: `POSTGRES_PASSWORD`, `SONAR_TOKEN`, e os `VPS_*` listados em `deploy` e `deploy-web`. Valores ficam no GitHub. Nenhum segredo novo foi criado nesta entrega.

## Ambientes

- `Staging`: `unit-tests`, `integrated-tests`, `functional-tests`, `build`.
- `Production`: `deploy`, `deploy-web`.

## Histórico

- RQ#0001: job `verificar-sourcemap-producao` e passo `Verificar sourcemap publicado` em `deploy-web`. Bloqueio de sourcemap no build e no publicado.
