# Trocado

**Suas finanças, com clareza.** Um app de finanças pessoais feito em .NET 10 e Blazor, no ar e de graça.

🔗 **https://trocado.pages.dev** · 🟢 [Status da Api](https://stats.uptimerobot.com/LfsR1cafju)

![Painel do mês no tema escuro](docs/images/01-painel-escuro.jpg)

> A Api roda no plano grátis do Render, que "dorme" sem uso. Um monitor do UptimeRobot chama o
> `/health` a cada 5 minutos para mantê-la acordada, e a [página de status](https://stats.uptimerobot.com/LfsR1cafju)
> mostra o histórico. Se mesmo assim ela estiver dormindo, o site mostra "Acordando o servidor..." por cerca de 1 minuto.

## O que dá para fazer

- **Lançamentos** de receitas e despesas, por mês e por categoria
- **Contas do mês**: aluguel, internet, assinaturas e salário cadastrados uma vez viram um checklist mensal com vencimento e aviso de atraso; "Lançar" cria o lançamento com o valor real do mês
- **Previsão do fim do mês**: "nesse ritmo, você termina o mês com R$ X", somando as contas que faltam pagar, as receitas a receber e a média de gastos do dia a dia dos últimos meses
- **Perfil dos últimos 3 meses**: No vermelho, No limite, Equilibrado ou Poupador, pela parte da renda que sobrou, sempre com um próximo passo (e sem rótulo errado para quem ainda não lançou receitas)
- **Orçamento por categoria**: um limite mensal para cada despesa, com barra que muda de cor perto do limite
- **Painel do mês**: receitas, despesas, saldo, quanto resta de cada orçamento e de onde veio o dinheiro, com gráfico de rosca dos gastos por categoria e de barras com receitas e despesas dos últimos 6 meses
- **Metas** (uma viagem, uma reserva de emergência) com depósitos, retiradas e progresso
- **Relatório mensal** para baixar em **PDF** ou **CSV** (abre direto no Excel em português)
- **Conta com confirmação de e-mail**: só entra quem confirmou
- **Esqueci minha senha**: link por e-mail que vale 1 hora e funciona uma vez só
- **Excluir a conta**: apaga a conta e todos os dados dela de uma vez (pede a senha de novo, como o GitHub e o Google)
- **Privacidade às claras**: uma página em linguagem simples com o que fica guardado, onde (e em qual país) e quem pode ver
- **Enviar feedback** de qualquer tela: ideia, problema ou elogio. Fica salvo e chega por e-mail, e "Responder" fala direto com quem escreveu
- **Sessão que se renova sozinha**: access token de 15 minutos + refresh token com rotação e detecção de reuso; sair ou trocar a senha encerra as sessões na Api
- **Saudação pelo horário** ("Boa noite, Bruno"), com o nome opcional da conta e um avatar com a inicial
- **Tema claro e escuro**, seguindo o sistema ou a escolha do usuário
- Layout que funciona no celular

| Lançamentos | Metas | Tema claro |
|---|---|---|
| ![Lista de lançamentos](docs/images/02-lancamentos.jpg) | ![Metas com progresso](docs/images/03-metas.jpg) | ![Painel no tema claro](docs/images/04-painel-claro.jpg) |

## Tecnologias

| Camada | Tecnologia |
|---|---|
| Api | .NET 10, ASP.NET Core **Minimal API** |
| Dados | Entity Framework Core + **PostgreSQL** (Npgsql, nomes em snake_case) |
| Autenticação | **ASP.NET Identity** + **JWT** com **refresh token** (rotação), rate limiting no login, bloqueio após 5 tentativas |
| Front-end | **Blazor WebAssembly** + MudBlazor |
| Relatórios e e-mail | QuestPDF, MailKit (SMTP) |
| Testes | xUnit + **Testcontainers** (Postgres de verdade em Docker) + WebApplicationFactory |
| Entrega | Docker, **GitHub Actions** (CI/CD), Render, Cloudflare Pages, Supabase, Brevo |

## Arquitetura

```
src/
  Trocado.Core   regras compartilhadas: modelos, requests (com validação), respostas, contratos dos handlers
  Trocado.Api    Minimal API: endpoints, handlers com EF Core, Identity/JWT, e-mail, relatórios
  Trocado.Web    Blazor WebAssembly: telas, autenticação no navegador, handlers que chamam a Api
tests/
  Trocado.Tests  testes de unidade, de integração com banco e de ponta a ponta na Api
```

O `Core` é compartilhado pela Api e pelo Blazor: a mesma validação de um formulário roda no navegador e no servidor.

```
Navegador (Blazor) ──HTTPS + JWT──► Api (Render, Docker) ──► PostgreSQL (Supabase)
        ▲                                │
        └──── link de confirmação ◄──── e-mail (Brevo, SMTP)
```

### Decisões que valem a pena contar

- **Simples de propósito.** A primeira versão usava Clean Architecture completa (repositórios, Unit of Work, várias camadas). Para o tamanho do problema, era peso sem benefício. O projeto recomeçou com três projetos e o `DbContext` direto nos handlers.
- **Toda resposta tem o mesmo formato** (`data`, `message`, `statusCode`), inclusive erros. Um handler global transforma exceções inesperadas em 500 sem expor detalhes.
- **O usuário vem sempre do token, nunca do corpo da requisição.** Pedir um recurso de outro usuário devolve 404, e não 403, para não revelar que ele existe.
- **Dinheiro é arredondado como as pessoas esperam.** O `Math.Round` do .NET usa, por padrão, o arredondamento bancário (106,25 → 106,2). Aqui usamos `MidpointRounding.AwayFromZero`.
- **Os links de e-mail sobrevivem a reinícios.** As chaves que assinam esses links ficam no banco, e não no disco do container, que o Render apaga a cada deploy.
- **Content-Security-Policy de verdade.** O token fica no navegador, então um script injetado (XSS) poderia roubá-lo. A CSP só deixa rodar os arquivos do próprio site e os 3 scripts inline do `index.html`, liberados pelo **hash** (calculado no deploy, porque o .NET gera um deles a cada build), e só deixa chamar a Api.
- **Acessível:** nota 100 de acessibilidade no Lighthouse em todas as telas (títulos em ordem, contraste AA, barras de progresso com nome, links que não dependem só da cor).
- **CSV seguro para o Excel:** separador `;`, BOM e proteção contra *CSV injection* (célula começando com `=`).

## Rodando na sua máquina

Pré-requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download) e Docker.

```bash
# 1. Banco (Postgres na porta 5433) e caixa de e-mail falsa (Mailpit)
docker compose up -d postgres mailpit

# 2. Chave do JWT, guardada fora do repositório (user-secrets)
dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)" --project src/Trocado.Api

# 3. Api em http://localhost:5007 (aplica as migrations na subida)
dotnet run --project src/Trocado.Api -- --Database:MigrateOnStartup=true

# 4. Em outro terminal, o site em http://localhost:5116
dotnet run --project src/Trocado.Web
```

Os e-mails (confirmação e nova senha) não saem da sua máquina: aparecem em **http://localhost:8025** (Mailpit).

## Testes

```bash
dotnet test
```

São **600 testes**. Os de banco sobem um PostgreSQL 17 de verdade com Testcontainers, então o Docker precisa estar rodando. Eles cobrem as regras de negócio, os endpoints da Api (status, envelope de resposta, isolamento entre usuários) e partes do Blazor, como a leitura do token e o tratamento de erros da Api.

## Deploy

Cada push na `main` roda o build e todos os testes. **Só se tudo passar**, o GitHub Actions publica a Api no Render e o site no Cloudflare Pages. Nenhum segredo fica no repositório: connection string, chave do JWT e chave do SMTP ficam nas configurações dos serviços.

O passo a passo completo, do zero e de graça, está em [docs/deploy.md](docs/deploy.md).

## Próximos passos

- Carteiras (conta corrente, cartão, dinheiro)
- Lembrete por e-mail das contas que vencem
- Importação de extrato bancário (CSV/OFX)
- Receita prevista por categoria
- Tela "Seus aparelhos", para encerrar a sessão de um aparelho específico
