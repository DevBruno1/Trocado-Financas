# Deploy do Trocado (Supabase + Render + Cloudflare Pages)

Guia para colocar o Trocado no ar **de graça**. O código já está pronto; aqui você cria as contas,
copia alguns valores e liga o deploy automático no GitHub. Leva uns 40 minutos na primeira vez.

```
GitHub (push na main)
   │  CI: build + todos os testes (Postgres de verdade via Testcontainers)
   │  só se passar ↓
   ├──► Render ............. Api (Docker)    https://trocado-api-tvka.onrender.com
   │       │  aplica as migrations ao subir; /health confere o banco
   │       ▼
   │    Supabase ........... Postgres (Session pooler)
   │
   └──► Cloudflare Pages ... Blazor          https://trocado.pages.dev

   + UptimeRobot chama o /health a cada 5 min: a Api não dorme e o Supabase não pausa
   + tarefa agendada (a cada 2 dias) chama o /health: reserva, caso o monitor pare
   + e-mail de confirmação de cadastro sai por SMTP (Brevo)
```

> Planos gratuitos mudam com frequência. Antes de criar cada conta, confira os limites
> atuais na página de preços. Os nomes de botões abaixo também podem ter mudado: o conceito é o mesmo.

## O que o plano grátis custa em experiência

| Serviço | O porém | Como o Trocado lida |
|---|---|---|
| **Render** | A Api "dorme" depois de ~15 min sem uso e leva ~1 min para acordar | Um monitor externo chama o `/health` a cada 5 min (passo 7). Se ela dormir mesmo assim, o site começa a acordá-la no instante em que a página abre e mostra "Acordando o servidor..." em vez de parecer travado |
| **Render** | 750 horas grátis por mês, somando **todos** os serviços grátis da conta | A Api ligada o mês todo gasta ~744 h: cabe só se ela for o único serviço grátis |
| **Supabase** | Pausa o projeto depois de 1 semana sem uso | A tarefa `keep-alive.yml` chama o `/health` (que consulta o banco) a cada 2 dias |
| **Supabase** | Sem backup no plano grátis | Para portfólio, aceitável. Com dados reais, considere o plano pago |
| **Brevo** | 300 e-mails por dia e rodapé "Sent with Brevo" | Sobra para confirmações de cadastro |

**Use a mesma região** para a Api e o banco: **EUA Leste** (Render `virginia` + Supabase `us-east-1`).
Cada tela faz várias consultas ao banco; com os dois perto, cada uma leva milissegundos, e não
dezenas de milissegundos atravessando continentes.

---

## 1. Banco: Supabase

1. Crie a conta em supabase.com → crie uma **organização** (plano Free) → **New project**
   - Nome: `trocado` · Região: **East US (North Virginia)**
   - **Desmarque "Enable Data API".** Ela cria endpoints REST públicos para as tabelas do banco
     (inclusive a de usuários). O Trocado não usa: a Api fala direto com o Postgres.
   - **Senha do banco:** gere pelo botão do Supabase e **guarde**. Ela não aparece de novo.
2. No projeto: **Connect** → aba **Direct** → **Session pooler** → Type **.NET**.
   - Por que *Session pooler*: a conexão "direta" do Supabase é só IPv6, e o Render sai por IPv4.
     O pooler em **modo sessão** funciona em IPv4 e com o Npgsql sem ajustes.
     (Não use o *Transaction pooler*, porta 6543: ele quebra o cache de comandos do Npgsql.)
3. Monte a connection string com os dados que o Supabase mostrar (guarde para o passo 4):

```
Host=aws-<N>-us-east-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<id-do-projeto>;Password="<senha>";SSL Mode=Require;Maximum Pool Size=10
```

> - **Senha entre aspas duplas:** a senha gerada costuma ter símbolos, e um `;` dentro dela
>   quebraria a connection string. O "percent-encode" que o Supabase sugere vale para o formato
>   de URL (`postgresql://...`), não para este.
> - **Não copie o `Trust Server Certificate=true`** que o Supabase sugere: essa opção foi removida
>   do Npgsql e a Api não sobe com ela. O `SSL Mode=Require` já criptografa a conexão.
> - **Não crie tabelas à mão.** A Api aplica as migrations sozinha na primeira subida.
> - `Maximum Pool Size=10`: o pooler grátis tem um limite de conexões; assim a Api não o esgota.

---

## 2. E-mail: Brevo (SMTP)

O cadastro exige confirmação de e-mail, então a Api precisa enviar e-mails de verdade.
O código fala **SMTP**, então qualquer provedor serve. O escolhido é o **Brevo**: plano grátis
permanente com **300 e-mails por dia**, sem domínio próprio. (Os e-mails do plano grátis saem com
um rodapé "Sent with Brevo".)

> Tentamos o SendGrid antes: o plano grátis dele virou um teste de 60 dias, e o login no
> navegador embutido travou no captcha. Por isso o Brevo.

1. Crie a conta em brevo.com.
2. Clique no seu nome (canto superior direito) → **Senders, Domains & Dedicated IPs → Senders →
   Add a sender**: From Name `Trocado` e o e-mail remetente (ex.: o seu Gmail). Confirme pelo
   e-mail que o Brevo enviar. Sem isso, ele recusa o envio.
3. Clique no seu nome → **SMTP & API → aba SMTP**:
   - anote o **Login** (algo como `xxxx@smtp-brevo.com`): é o usuário do SMTP;
   - clique em **Generate a new SMTP key** e copie a chave: ela aparece **uma vez só**. É a "senha".
   Guarde os dois para o passo 4.

O `render.yaml` já preenche o servidor (`smtp-relay.brevo.com`) e a porta (`2525`).

> **Por que 2525 e não a 587 de sempre:** desde setembro de 2025 o plano grátis do Render
> **bloqueia** a saída nas portas de e-mail 25, 465 e 587. A conexão não dá erro: fica esperando.
> O Brevo aceita a 2525, que não está bloqueada. (Num plano pago do Render, a 587 volta a funcionar.)

> Com um remetente @gmail.com, parte dos e-mails pode cair no spam (o Gmail não "assina"
> e-mails enviados por outros serviços). Com um **domínio próprio** autenticado no Brevo
> (registros SPF/DKIM), a entrega melhora muito. Para portfólio, o Gmail serve: a tela de
> cadastro já avisa "veja também a pasta de spam".

**Trocar de provedor depois**: no Render, mude só `Email__Smtp__Host`, `Email__Smtp__Username`,
`Email__Smtp__Password` e, se for outro remetente, `Email__FromAddress`. O Render reinicia a Api
com os valores novos; nenhum código ou deploy do site é necessário.

---

## 3. Site: Cloudflare Pages

1. Crie a conta em cloudflare.com.
2. **Workers & Pages → Create → Pages → Upload assets** (envio direto, sem ligar ao Git: quem
   publica é o nosso workflow). Nome do projeto: `trocado`. Envie qualquer arquivo só para criar;
   o workflow substitui tudo.
3. Anote a URL: `https://trocado.pages.dev` (ou o nome que sobrar livre).
4. **Account ID**: aparece na página inicial da conta (ou na URL do painel). Guarde.
5. **My Profile → API Tokens → Create Token → Custom token**, com a permissão
   **Account → Cloudflare Pages → Edit**. Guarde o token (ele aparece uma vez só).

> O `_headers` do projeto aplica cabeçalhos de segurança. O F5 em qualquer rota (`/metas`)
> funciona porque o site não tem `404.html`: o Cloudflare entende que é uma SPA.

---

## 4. Api: Render

1. Crie a conta em render.com e conecte o GitHub.
2. **New → Blueprint** → escolha o repositório. O Render lê o `render.yaml` e pede os valores
   marcados como segredo:

| Nome | Valor |
|---|---|
| `ConnectionStrings__DefaultConnection` | a connection string do passo 1 |
| `Cors__AllowedOrigins__0` | a URL do site (passo 3), **sem barra no final** |
| `Email__FrontendBaseUrl` | a mesma URL do site (é para onde o link do e-mail leva) |
| `AllowedHosts` | o endereço da Api, ex.: `trocado-api.onrender.com` (se o nome estiver em uso, o Render acrescenta um sufixo: confira depois de criar e ajuste) |
| `Email__FromAddress` | o remetente verificado no Brevo |
| `Email__Smtp__Username` | o Login da aba SMTP do Brevo |
| `Email__Smtp__Password` | a chave SMTP do Brevo (passo 2) |

   A **chave do JWT** o Render gera sozinho (`generateValue` no `render.yaml`). Ninguém precisa digitá-la.

3. O primeiro deploy começa na hora (leva alguns minutos). Quando terminar, abra
   `https://<sua-api>.onrender.com/health` → deve aparecer **Healthy**.
4. No serviço: **Settings → Deploy Hook** → copie a URL. Ela é um **segredo**: quem tem a URL
   consegue disparar deploys.

---

## 5. GitHub: segredos e variáveis

Repositório → **Settings → Secrets and variables → Actions**

**Secrets:**

| Nome | Valor |
|---|---|
| `RENDER_DEPLOY_HOOK_URL` | a URL do Deploy Hook (passo 4) |
| `CLOUDFLARE_API_TOKEN` | o token do passo 3 |
| `CLOUDFLARE_ACCOUNT_ID` | o Account ID do passo 3 |

**Variables:**

| Nome | Valor |
|---|---|
| `API_BASE_URL` | `https://<sua-api>.onrender.com/` (**com** barra no final) |
| `CLOUDFLARE_PAGES_PROJECT` | `trocado` (o nome do projeto no passo 3) |
| `DEPLOY_ENABLED` | `true`: liga o deploy e a tarefa `keep-alive` |

Agora: **Actions → Deploy → Run workflow**. Ele roda os testes, dispara o deploy da Api no Render
e publica o site no Cloudflare. Daí em diante, todo push na `main` faz isso sozinho.

---

## 6. Conferir

1. `https://<sua-api>.onrender.com/health` → `Healthy`
2. Abra o site, crie uma conta, confirme pelo e-mail (veja o spam), faça um lançamento e baixe o relatório.
3. **Actions → Keep alive → Run workflow** → deve terminar verde.

---

## 7. Api sempre acordada: UptimeRobot

A tarefa agendada do GitHub não serve para isso: o agendamento dela atrasa com frequência
(às vezes 15–30 min), justamente o tempo que o Render leva para pôr a Api para dormir.

1. Crie uma conta grátis em [uptimerobot.com](https://uptimerobot.com).
2. **New monitor**:
   - Tipo: **HTTP(s)**
   - Nome: `Trocado Api`
   - URL: `https://<sua-api>.onrender.com/health`
   - Intervalo: **5 minutes** (o menor do plano grátis)
3. Em **alert contacts**, deixe o seu e-mail: você fica sabendo se a Api ou o banco caírem.
4. Opcional: **Status pages → New** cria uma página pública de status, boa para pôr no README.

Para voltar a deixar a Api dormir (por exemplo, para economizar horas do Render), é só pausar o monitor.

---

## Problemas comuns

| Sintoma | Causa provável |
|---|---|
| Deploy no Render falha; no log: `OptionsValidationException` | Falta configuração obrigatória: `Email__*` ou a connection string. É de propósito: sem isso a Api não sobe. |
| `/health` não responde 200 | Connection string errada: confira se é a do **Session pooler**, o usuário `postgres.<id>` e o `SSL Mode=Require`. Ou o projeto do Supabase está **pausado** (reative no painel). |
| No navegador, erro de **CORS** | `Cors__AllowedOrigins__0` precisa ser **exatamente** a URL do site: `https://`, sem barra no final. |
| O link do e-mail abre `localhost` | `Email__FrontendBaseUrl` não foi configurado no Render. |
| Cadastro fica em "Criando conta..." e o e-mail não chega | Porta SMTP bloqueada pelo Render grátis (25/465/587). `Email__Smtp__Port` precisa ser `2525`. |
| E-mail de confirmação não chega | Remetente não verificado no Brevo, login ou chave SMTP trocados, limite de 300 por dia atingido, ou caiu no spam. Use o "reenviar". |
| "Acordando o servidor..." toda vez | Normal no plano grátis do Render depois de ~15 min sem uso. |
| Todos os logins dão 429 | O proxy reverso está desligado e todos compartilham o IP do Render. Confira se `ASPNETCORE_ENVIRONMENT` é `Production`. |
| A tarefa *Keep alive* parou de rodar | O GitHub desliga tarefas agendadas de repositórios sem commit por 60 dias. Faça um commit ou clique em *Enable workflow*. |

---

## O que o código já faz por você (checklist de produção)

- [x] Todos os endpoints exigem login, exceto cadastro, login, confirmação e `/health`
- [x] Segredos fora do repositório: connection string, chave SMTP e chave do JWT vêm do Render
- [x] A Api não sobe sem chave de JWT forte nem sem configuração de e-mail
- [x] HTTPS obrigatório: HSTS fora do dev, e o Render serve só HTTPS
- [x] CORS só com a origem do site (configurável)
- [x] Proxy reverso: o rate limiting usa o IP real do usuário (com teste)
- [x] Migrations automáticas na subida (com teste num banco vazio)
- [x] **Chaves que assinam os links de e-mail guardadas no banco**: os links continuam valendo
      depois que o Render reinicia o container (com teste)
- [x] Health check que confere o banco, usado pelo Render e pela tarefa agendada
- [x] Log do EF em Warning em produção (nada de SQL no log)
- [x] Deploy só depois dos testes passarem
- [x] Cabeçalhos de segurança no site; F5 em qualquer rota funciona
- [x] **Content-Security-Policy** sem `'unsafe-inline'` em script: o deploy calcula o hash dos
      scripts inline do `index.html` publicado (`scripts/add-csp.mjs`) e só a Api pode ser chamada
- [x] Arquivos do .NET em cache com revalidação (ETag → 304). Sem "immutable": o fallback de SPA devolveria HTML no lugar de um arquivo que sumiu, e ele ficaria 1 ano no cache
- [x] Aviso "acordando o servidor" quando a Api está dormindo, e o site já começa a acordá-la ao abrir
- [x] Monitor externo (UptimeRobot) com página de status pública

**Fica para depois:** domínio próprio (melhora a entrega de e-mails), backup do banco e
monitoramento de erros em produção.
