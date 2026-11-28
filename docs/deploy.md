# Deploy do Trocado no Azure

Guia para colocar o Trocado no ar. O código já está pronto; aqui você cria os recursos no
Azure e liga o deploy automático no GitHub. Leva uns 40 minutos na primeira vez.

```
GitHub (push na main)
   │  CI: build + 386 testes (Postgres de verdade via Testcontainers)
   │  só se passar ↓
   ├──► Azure App Service ........ Api  (https://<sua-api>.azurewebsites.net)
   │         │  aplica as migrations ao subir; /health confere o banco
   │         ▼
   │    Azure Database for PostgreSQL (Flexible Server)
   │
   └──► Azure Static Web Apps .... Blazor (https://<seu-site>.azurestaticapps.net)
```

> Os nomes, telas e preços do portal do Azure mudam com o tempo. Se algo estiver diferente,
> o conceito é o mesmo: procure a opção equivalente.

---

## 0. Antes de começar

- **Conta:** o *Azure for Students* (azure.microsoft.com/free/students) dá crédito anual sem cartão,
  entrando com o e-mail da faculdade. Confira o valor e as regras atuais na página.
- **Gaste com consciência:** o Postgres gerenciado consome crédito **todo mês, mesmo parado**.
  No passo 6 há como acompanhar e como desligar tudo.
- **Gere a chave do JWT** (guarde para o passo 3; nunca a coloque no repositório):

```powershell
[Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }))
```

---

## 1. Grupo de recursos

Portal do Azure → **Resource groups** → **Create**
- Nome: `rg-trocado`
- Região: **Brazil South** (mais perto dos usuários). Se a sua assinatura de estudante não
  permitir, use **East US 2**. Use a **mesma região** em todos os passos.

> Tudo do Trocado fica neste grupo. Para apagar tudo de uma vez no futuro, basta excluir o grupo.

---

## 2. Banco: Azure Database for PostgreSQL – Flexible Server

**Create** → *Azure Database for PostgreSQL flexible server*
- Grupo: `rg-trocado` · Nome: `trocado-db-<seu-nome>` (precisa ser único no mundo)
- Versão: **17** (a mesma do Docker e dos testes)
- **Compute + storage → Burstable, B1ms**, armazenamento mínimo. É o mais barato e sobra para o Trocado.
- Autenticação: **PostgreSQL authentication only** → crie o usuário e a senha do administrador
- **Networking → Public access**, e marque **"Allow public access from any Azure service within Azure
  to this server"**. Isso libera a Api (que está no Azure) sem abrir o banco para a internet.
  *Não* adicione regra liberando "qualquer IP".

Depois de criado: **Databases → Add** → nome `trocado`.

Monte a connection string (guarde para o passo 3):

```
Host=trocado-db-<seu-nome>.postgres.database.azure.com;Port=5432;Database=trocado;Username=<usuário>;Password=<senha>;SSL Mode=Require
```

> `SSL Mode=Require`: o Azure só aceita conexões criptografadas.
> As **tabelas não precisam ser criadas à mão**: a Api aplica as migrations sozinha na primeira subida.

---

## 3. Api: App Service

**Create** → *Web App*
- Grupo: `rg-trocado` · Nome: `trocado-api-<seu-nome>` → vira `https://trocado-api-<seu-nome>.azurewebsites.net`
- Publish: **Code** · Runtime: **.NET 10** · Sistema: **Linux**
- Plano: **Basic B1** (sempre ligado). O **Free F1** também funciona para portfólio, mas "dorme"
  sem uso e tem limite diário de CPU: a primeira visita do dia demora.

Depois de criado, em **Settings**:

**Environment variables → App settings** (um por linha; `__` = `:` na configuração do .NET):

| Nome | Valor |
|---|---|
| `ConnectionStrings__DefaultConnection` | a connection string do passo 2 |
| `Jwt__Key` | a chave gerada no passo 0 |
| `Cors__AllowedOrigins__0` | o endereço do site do passo 4, **sem barra no final**. Volte aqui depois de criá-lo. |
| `AllowedHosts` | `trocado-api-<seu-nome>.azurewebsites.net` |

> O `ASPNETCORE_ENVIRONMENT` já é `Production` por padrão no Azure, e isso liga o
> `appsettings.Production.json`: migrations na subida, proxy reverso e log do EF em Warning.

**Configuration → General settings:**
- **HTTPS Only: On**
- **SCM Basic Auth Publishing Credentials: On** (sem isso, o "publish profile" abaixo não funciona)

**Monitoring → Health check:** ligue, caminho **`/health`**.

**Overview → Download publish profile**: guarde o arquivo, que é um segredo (passo 5).

---

## 4. Site: Static Web Apps

**Create** → *Static Web App*
- Grupo: `rg-trocado` · Nome: `trocado-web` · Plano: **Free**
- Deployment source: **Other** (o nosso workflow publica; não deixe o Azure criar um workflow próprio)

Depois de criado:
- Copie a **URL** (`https://<algo>.azurestaticapps.net`) e volte ao passo 3 para preencher o `Cors__AllowedOrigins__0`.
- **Manage deployment token** → copie o token (passo 5).

---

## 5. GitHub: segredos e variáveis

Repositório → **Settings → Secrets and variables → Actions**

**Secrets** (ficam escondidos, nem você consegue ler de novo):

| Nome | Valor |
|---|---|
| `AZURE_WEBAPP_PUBLISH_PROFILE` | o **conteúdo inteiro** do arquivo do passo 3 |
| `AZURE_STATIC_WEB_APPS_TOKEN` | o token do passo 4 |

**Variables:**

| Nome | Valor |
|---|---|
| `AZURE_WEBAPP_NAME` | `trocado-api-<seu-nome>` |
| `API_BASE_URL` | `https://trocado-api-<seu-nome>.azurewebsites.net/` (**com** barra no final) |
| `DEPLOY_ENABLED` | `true` (é o que liga o workflow de deploy) |

Agora: **Actions → Deploy → Run workflow**. Ele roda os testes, publica a Api (e espera o
`/health` responder) e publica o site. Daí em diante, todo push na `main` faz isso sozinho.

---

## 6. Conferir, acompanhar e desligar

**Conferir:**
1. `https://trocado-api-<seu-nome>.azurewebsites.net/health` → `Healthy`
2. Abra o site, crie uma conta e faça um lançamento.

**Acompanhar o custo:** *Cost Management → Budgets* → crie um orçamento com alerta por e-mail
(por exemplo, em 50% e 80% do crédito).

**Pausar o banco** quando não estiver usando: no Flexible Server, **Stop** (o Azure religa
sozinho depois de alguns dias; confira o prazo atual na tela).

**Apagar tudo:** exclua o grupo `rg-trocado`.

---

## Problemas comuns

| Sintoma | Causa provável |
|---|---|
| Api não sobe; no *Log stream*: `OptionsValidationException` ... `Key` | `Jwt__Key` ausente ou com menos de 32 caracteres. É de propósito: sem chave forte a Api não sobe. |
| `/health` não responde 200 | O banco recusou a conexão: confira a connection string, o `SSL Mode=Require` e a opção "Allow ... Azure services" no passo 2. |
| No navegador, erro de **CORS** | O `Cors__AllowedOrigins__0` precisa ser **exatamente** a URL do site: `https://`, sem barra no final. |
| F5 numa página do site dá 404 | O `staticwebapp.config.json` não foi publicado: confira o passo de publish do workflow. |
| Todos os logins dão 429 | O proxy reverso está desligado e todos compartilham o IP do Azure. Confira se o ambiente é `Production`. |

---

## O que o código já faz por você (checklist de produção)

- [x] Nunca publicar antes do login: todos os endpoints exigem token, desde o bloco 4
- [x] Segredos fora do repositório: connection string e chave do JWT vêm de App settings
- [x] A Api não sobe sem uma chave de JWT forte
- [x] HTTPS obrigatório: HSTS e redirecionamento fora do dev, além do *HTTPS Only* do Azure
- [x] CORS só com a origem do site (configurável)
- [x] Proxy reverso: o rate limiting usa o IP real do usuário (com teste)
- [x] Migrations automáticas e seguras na subida (com teste num banco vazio)
- [x] Health check que confere o banco, usado pelo Azure e pelo deploy
- [x] Log do EF em Warning em produção (nada de SQL no log)
- [x] Deploy só depois dos testes passarem
- [x] Cabeçalhos de segurança no site; F5 em qualquer rota funciona

**Fica para a v2:** Content-Security-Policy no site, domínio próprio, backup e restauração
testados do banco, e Application Insights para monitorar erros em produção.
