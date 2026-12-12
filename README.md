# insimax — Plataforma operacional de chamados e externos

<img src="src/InsiMAX/wwwroot/img/insimax-simbolo.svg" width="56" alt="Símbolo InsiMAX" />

Aplicação web em **C# / ASP.NET Core 8 (Razor Pages)** para registrar chamados, acompanhar desvios de inspeção, exportar tudo para Excel de forma organizada e visualizar a operação num dashboard.

## O que tem

| Módulo | O que faz |
|---|---|
| **Dashboard** | KPIs (chamados, média por dia útil, % com desvio, ACT, desvios, % reprovação incorreta), volume mensal, ritmo diário, tipos de fluxo, principais anotações, desvios por mês e por autorização, ranking de operadores, colaboradores e cooperativas. Filtros por período, operador e fluxo. |
| **Chamados** | Registro rápido (botão *Salvar e registrar outro* / `Ctrl+Enter`), máscara de CPF/CNPJ e COOP_PA, aviso de chamado duplicado, filtros, busca e paginação. |
| **Desvios** | Registro das inspeções com hierarquia (inspetor → liderança → coordenação) preenchida automaticamente pelo cadastro de Equipes. |
| **Equipes** | Estrutura dos times (aba *Times* da planilha), com desligamento/reativação. |
| **Importar colaboradores** | Lista de colaboradores avaliados (planilha, CSV ou texto colado), com modelo para download. Chamados e desvios são registrados direto no sistema. |
| **Exportar Excel** | Arquivo com aba **Resumo** (indicadores e tabelas), aba com a base completa (filtro automático e cabeçalho congelado) e **uma aba por mês**, no mesmo formato da planilha original. |
| **Relatórios** | Visão geral, Chamados ou Qualidade por período: indicadores, leitura automática dos dados (“o que os dados mostram”), pontos de atenção, gráficos e tabelas. Baixa em **PDF** ou **PowerPoint** (gráficos editáveis) e encaminha por compartilhamento, e-mail ou resumo copiado. |
| **Configurações** | Só admin: auditoria de atividades, uso de armazenamento e exclusão de dados. |
| **Usuários** | Perfis *Admin*, *Operador* (registra/edita) e *Leitura* (consulta e exporta). |

## Publicar no Render + Neon

O banco é um PostgreSQL gratuito e permanente no **Neon** (neon.com); o site roda no **Render**.

1. No Neon, crie um projeto na região **AWS US East 1 (N. Virginia)** e copie a connection string em **Connect** (com *Connection pooling* desligado).
2. No Render: **New → Blueprint** e escolha este repositório (ou crie um Web Service com runtime Docker).
3. Preencha `DATABASE_URL` com a connection string do Neon e `ADMIN_PASSWORD` com a senha do primeiro acesso (usuário `admin`).
4. Ao final do deploy, entre como `admin` e envie a lista de colaboradores em **Importar colaboradores**.

> O plano Free do Neon tem 1 GB por projeto e não expira. O serviço web free do Render "dorme" após 15 min sem acesso; o primeiro acesso depois disso leva ~30–50 s.

### Variáveis de ambiente

| Variável | Uso |
|---|---|
| `DATABASE_URL` | Connection string do PostgreSQL (Neon). Sem ela, o app grava num arquivo local `App_Data/insimax.json`. |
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
