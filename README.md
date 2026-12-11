# InsiMAX — Plataforma de chamados externos operacionais

Aplicação web em **C# / ASP.NET Core 8 (Razor Pages)** para registrar chamados, acompanhar desvios de inspeção, exportar tudo para Excel de forma organizada e visualizar a operação num dashboard.

## O que tem

| Módulo | O que faz |
|---|---|
| **Dashboard** | KPIs (chamados, média por dia útil, % com desvio, ACT, desvios, % reprovação incorreta), volume mensal, ritmo diário, tipos de fluxo, principais anotações, desvios por mês e por autorização, ranking de operadores, colaboradores e cooperativas. Filtros por período, operador e fluxo. |
| **Chamados** | Registro rápido (botão *Salvar e registrar outro* / `Ctrl+Enter`), máscara de CPF/CNPJ e COOP_PA, aviso de chamado duplicado, filtros, busca e paginação. |
| **Desvios** | Registro das inspeções com hierarquia (inspetor → liderança → coordenação) preenchida automaticamente pelo cadastro de Equipes. |
| **Equipes** | Estrutura dos times (aba *Times* da planilha), com desligamento/reativação. |
| **Importar planilhas** | Lê as planilhas atuais (*Chamados* e *Inspeções*), aba por aba, ignorando registros repetidos. |
| **Exportar Excel** | Arquivo com aba **Resumo** (indicadores e tabelas), aba com a base completa (filtro automático e cabeçalho congelado) e **uma aba por mês**, no mesmo formato da planilha original. |
| **Usuários** | Perfis *Admin*, *Operador* (registra/edita) e *Leitura* (consulta e exporta). |

## Publicar no Render

1. Suba esta pasta para um repositório no GitHub.
2. No Render: **New → Blueprint** e escolha o repositório. O `render.yaml` cria o banco PostgreSQL (`insimax-db`) e o serviço web (`insimax`) já ligados.
3. Quando o Render pedir, informe `ADMIN_PASSWORD` (senha do primeiro acesso, usuário `admin`).
4. Ao final do deploy, abra a URL, entre como `admin` e vá em **Importar planilhas** para carregar o histórico.

> O plano *free* do PostgreSQL do Render expira em 30 dias e o serviço web free "dorme" após 15 min sem acesso. Para uso diário da operação, use `basic-256mb` no banco e o plano *Starter* no serviço.

### Variáveis de ambiente

| Variável | Uso |
|---|---|
| `DATABASE_URL` | URL do PostgreSQL (preenchida pelo Blueprint). Sem ela, o app grava num arquivo local `App_Data/insimax.json`. |
| `ADMIN_USER` / `ADMIN_PASSWORD` | Usuário administrador criado no primeiro start (só se ainda não houver usuários). |
| `TZ` | Fuso horário (padrão `America/Sao_Paulo`). |

## Rodar localmente

```bash
cd src/InsiMAX
dotnet run
# abre em http://localhost:5000 — usuário admin / senha insimax123 (sem ADMIN_PASSWORD definida)
```

Para usar um PostgreSQL local: `export DATABASE_URL=postgres://usuario:senha@localhost:5432/insimax`.

## Estrutura

```
src/InsiMAX
├── Data/        IDataStore + PostgreSQL (produção) + JSON (local)
├── Models/      Chamado, Desvio, MembroTime, Usuario, catálogos
├── Services/    Importação, exportação Excel (sem dependências), dashboard, filtros
├── Pages/       Telas (Razor Pages)
└── wwwroot/     CSS, JS, Chart.js e fontes (tudo local, sem CDN)
```

As tabelas são criadas automaticamente no primeiro start. As chaves que protegem o login também ficam no banco, então ninguém é deslogado a cada deploy.
