# dotnet-async-paralelismo

Projeto de estudo em **.NET 10** sobre **async/await**, **paralelismo** e **concorrência** aplicados a dois microsserviços que conversam entre si e usam **PostgreSQL** com **Entity Framework Core**.

Cada etapa do roteiro foi implementada e testada em sequência. O progresso completo está em [EstudoServicos/ETAPAS.md](EstudoServicos/ETAPAS.md).

## Objetivo

Aprender, na prática, os problemas reais de concorrência em um sistema de vendas:

| Conceito | Onde aparece |
|---|---|
| Paralelismo para CPU (`PLINQ`, `Parallel.ForEach`) | Relatório de valor em estoque e benchmark |
| I/O concorrente (`Task.WhenAll`) | Busca de vários produtos no Catálogo ao criar um pedido |
| Reserva de estoque sob concorrência | Bloqueio pessimista (`FOR UPDATE`) e otimista (`xmin`) |
| Compensação (saga simples) | Estorno do estoque quando o pagamento falha |
| Produtor/consumidor | `Channel<T>` limitado + `BackgroundService` processando pagamentos |
| Condição de corrida | `contador sem proteção` x `Interlocked` x `lock` |

## Arquitetura

```
                 ┌────────────────────┐        HTTP         ┌────────────────────┐
  cliente  ───▶  │   Pedidos.Api      │ ─────────────────▶  │   Catalogo.Api     │
                 │   porta 5102       │  reservar / estornar│   porta 5101       │
                 │                    │  buscar produto     │                    │
                 │  PagamentoWorker   │                     │  estoque (com      │
                 │  Channel<int>      │                     │  reserva pessimista│
                 └─────────┬──────────┘                     │  ou otimista)      │
                           │                                └─────────┬──────────┘
                    schema pedidos                           schema catalogo
                           │                                         │
                           └──────────────┬──────────────────────────┘
                                          ▼
                          PostgreSQL 17 · database `estudo`
```

- **Catalogo.Api** é dono de produtos, estoque e movimentações de estoque.
- **Pedidos.Api** é dono de clientes, pedidos, itens e pagamentos. Ele guarda só o `ProdutoId` (sem chave estrangeira) e copia nome e preço do produto no momento da compra.
- Os dois serviços compartilham o mesmo servidor PostgreSQL, mas cada um tem seu **schema**. Um serviço nunca lê a tabela do outro.

## Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download) (o projeto foi testado com `10.0.115`)
- PostgreSQL 17 acessível em `localhost:5432` (qualquer forma de subir serve: Docker, Podman ou instalação local)
- Ferramenta do EF Core para migrations:

  ```bash
  dotnet tool install --global dotnet-ef
  ```

## Como rodar

### 1. Criar o banco

Crie o database `estudo` no servidor PostgreSQL. Com `psql`:

```bash
psql -h localhost -U postgres -c "CREATE DATABASE estudo;"
```

Os schemas `catalogo` e `pedidos` são criados pelas migrations, mas você pode criá-los antes se preferir:

```sql
CREATE SCHEMA IF NOT EXISTS catalogo;
CREATE SCHEMA IF NOT EXISTS pedidos;
```

### 2. Configurar as connection strings

As senhas **não ficam no git**. Os arquivos `appsettings.Development.json` estão no `.gitignore`, então você precisa criá-los em cada serviço.

`EstudoServicos/Catalogo.Api/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "Catalogo": "Host=localhost;Port=5432;Database=estudo;Username=postgres;Password=SUA_SENHA;Search Path=catalogo"
  }
}
```

`EstudoServicos/Pedidos.Api/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "Pedidos": "Host=localhost;Port=5432;Database=estudo;Username=postgres;Password=SUA_SENHA;Search Path=pedidos"
  }
}
```

### 3. Aplicar as migrations

```bash
cd EstudoServicos/Catalogo.Api
dotnet ef database update

cd ../Pedidos.Api
dotnet ef database update
```

### 4. Subir os dois serviços

Em terminais separados:

```bash
# Terminal 1: Catálogo em http://localhost:5101
cd EstudoServicos/Catalogo.Api
dotnet run --launch-profile http

# Terminal 2: Pedidos em http://localhost:5102
cd EstudoServicos/Pedidos.Api
dotnet run --launch-profile http
```

Em `Development`, cada serviço cria os dados de teste automaticamente se as tabelas estiverem vazias:

- **Catálogo:** 20 produtos em 4 categorias. Os produtos 1 e 2 têm estoque 1, o produto 3 tem estoque 0.
- **Pedidos:** 5 clientes (`ana@exemplo.com`, `bruno@exemplo.com`, etc.).

> **Ordem:** suba o Catálogo antes do Pedidos. O Pedidos chama o Catálogo para buscar produtos e reservar estoque.

A URL do Catálogo que o Pedidos usa fica em `EstudoServicos/Pedidos.Api/appsettings.json`, na chave `Catalogo:BaseUrl`.

## Endpoints principais

### Catálogo (`http://localhost:5101`)

| Método | Rota | Descrição |
|---|---|---|
| GET | `/api/produtos` | Lista produtos com estoque |
| GET | `/api/produtos/{id}` | Produto por id (404 se não existir) |
| POST | `/api/produtos` | Cria produto com estoque inicial |
| GET | `/api/estoque/{produtoId}` | Estoque do produto |
| POST | `/api/estoque/{produtoId}/repor` | Repõe estoque (gera movimentação `Entrada`) |
| POST | `/api/estoque/reservar` | Reserva vários itens de uma vez, tudo ou nada (409 se faltar estoque) |
| POST | `/api/estoque/estornar` | Devolve o estoque reservado por um pedido (idempotente) |
| GET | `/api/relatorios/valor-estoque-por-categoria` | Valor em estoque agregado por categoria |
| GET | `/api/relatorios/benchmark?quantidade=2000000` | Compara sequencial, PLINQ e `Parallel.ForEach` |

### Pedidos (`http://localhost:5102`)

| Método | Rota | Descrição |
|---|---|---|
| GET | `/api/clientes` | Lista clientes |
| GET | `/api/clientes/{id}` | Cliente por id |
| POST | `/api/pedidos` | Cria pedido e responde **202** com status `Pendente`; o pagamento é processado em segundo plano |
| GET | `/api/pedidos/{id}` | Pedido com itens e pagamento |
| GET | `/api/catalogo/produtos/{id}` | Diagnóstico: consulta um produto no Catálogo |
| GET | `/api/estudo/busca-paralela` | Compara `await` sequencial x `Task.WhenAll` (só Development) |
| POST | `/api/estudo/contador/experimento` | Condição de corrida com 1M de incrementos (só Development) |

Exemplo de pedido:

```bash
curl -X POST http://localhost:5102/api/pedidos \
  -H "Content-Type: application/json" \
  -d '{"clienteId":1,"metodo":"Pix","itens":[{"produtoId":5,"quantidade":2},{"produtoId":6,"quantidade":1}]}'
```

Depois de alguns segundos, `GET /api/pedidos/{id}` mostra o pedido como `Pago` (pagamento aprovado) ou `Cancelado` (recusado, com o estoque devolvido).

## Testes de concorrência

Os cenários abaixo foram verificados manualmente com `curl`. Eles estão descritos em [ETAPAS.md](EstudoServicos/ETAPAS.md).

- **Disputa pela última unidade:** 50 reservas simultâneas do mesmo produto com estoque 1 resultam em 1 reserva aprovada e 49 recusadas. Vale para as duas estratégias (`Pessimista` e `Otimista`).
- **Consistência de pedidos:** 12 pedidos simultâneos do mesmo produto não vendem mais unidades do que existem em estoque.
- **Condição de corrida:** 1M de incrementos concorrentes perdem 669.700 sem proteção; com `Interlocked` ou `lock`, nenhum.

Para trocar a estratégia de reserva, use a chave `Estoque:EstrategiaReserva` no `appsettings.json` do Catálogo (`Pessimista` ou `Otimista`).

## Estrutura do repositório

```
dotnet-async-paralelismo/
├── .claude/                       # skills e regras do Claude Code (estudo)
├── EstudoServicos/
│   ├── EstudoServicos.slnx
│   ├── ETAPAS.md                  # progresso e resultados de cada etapa
│   ├── Catalogo.Api/              # produtos, estoque e relatórios
│   └── Pedidos.Api/               # clientes, pedidos, pagamentos e worker
└── README.md
```

## Limitações conhecidas

Este é um projeto de estudo, então algumas simplificações são intencionais:

- **Sem autenticação**: qualquer cliente pode criar pedidos para qualquer `ClienteId`.
- **Pagamento simulado**: demora de 200 a 1500 ms e aprova cerca de 80% das vezes.
- **Fila em memória**: o `Channel<T>` não sobrevive a um restart. Na partida, o Pedidos recoloca na fila os pedidos ainda `Pendente`, mas isso não substitui um broker de mensagens.
- **Estorno sem reconciliação**: se o estorno falhar depois de uma recusa, só há um log de erro. Em produção seria preciso uma rotina que compare pedidos cancelados com as reservas.
- **Sem HTTPS**: use os perfis `http` nos comandos acima.
