---
name: dotnet-microsservicos-estudo
description: Implementa, em etapas pequenas e verificáveis, o projeto de estudo EstudoServicos em .NET com dois microsserviços monolíticos (Catalogo.Api com Produto, Estoque e MovimentacaoEstoque; Pedidos.Api com Cliente, Pedido, ItemPedido e Pagamento), PostgreSQL e Entity Framework Core, com foco em concorrência (async/await, Task.WhenAll, reserva de estoque, BackgroundService, Channel<T>) e paralelismo (Parallel.ForEach, PLINQ). Use sempre que o usuário pedir para continuar, retomar, implementar, criar ou testar qualquer parte do projeto EstudoServicos, das APIs de Catálogo ou Pedidos, de estoque, pedidos, pagamento, repositórios, migrations ou do docker-compose do banco, ou disser "próxima etapa", "etapa N", "continue o projeto", "faz o passo X", mesmo que não cite o nome da solução. Também use quando o usuário quiser estudar async, paralelismo ou concorrência aplicados a este projeto.
---

# Projeto de estudo: EstudoServicos (.NET + PostgreSQL)

Esta skill conduz a implementação do projeto **uma etapa por vez**. O objetivo é que o usuário aprenda e acompanhe cada passo, então o trabalho deve ser pequeno, verificado e explicado em português.

O modelo de dados completo (classes, mapeamento EF Core, seed e invariantes) está em `references/modelo-de-dados.md`. Leia esse arquivo antes de criar qualquer entidade, DbContext ou migration, e copie as classes dele sem renomear propriedades.

## Decisões já tomadas

- Dois serviços: `Catalogo.Api` e `Pedidos.Api`. O pagamento fica **dentro do Pedidos** (não há terceiro serviço).
- O **estoque fica no Catálogo**.
- **Sem autenticação.** `Cliente` é uma tabela simples no Pedidos, com registros de teste.
- Um único PostgreSQL, database `estudo`, schemas `catalogo` e `pedidos`.
- **PostgreSQL 17 já em execução** (containers do usuário, fora desta solução). Usar o servidor `dev` na porta 5432, usuário `postgres`, senha conforme o arquivo `docker.txt` na raiz do repositório. O database `estudo` ainda precisa ser criado nesse servidor. Não criar outro container de banco nem alterar a versão.
- Estrutura monolítica por API, sem estudar arquitetura: pastas `Controllers`, `Data`, `Interfaces`, `Models`, `Repositories`.
- Desenvolvimento em Linux. O SDK .NET instalado é o 10.0.115.
- Senhas não vão para o código versionado: a connection string de desenvolvimento fica em `appsettings.Development.json`, que deve estar no `.gitignore`.

## Decisões em aberto (usar o padrão abaixo até o usuário decidir)

| Tema | Padrão assumido | Onde é usado |
|---|---|---|
| Reserva de estoque | Primeiro bloqueio pessimista (`SELECT ... FOR UPDATE` em transação), depois comparar com concorrência otimista (`Versao`/xmin) | Etapa 6 |
| Simulação de pagamento | Atraso artificial de 200 a 1500 ms e aprovação aleatória (cerca de 80%) | Etapas 7 e 8 |
| Falha no pagamento | Pedido vai para `Cancelado` e o estoque é estornado | Etapa 7 |
| Versão do .NET | A do SDK instalado (`dotnet --list-sdks`); registrar em `ETAPAS.md` na etapa 0 | Todas |
| Testes xUnit e Swagger | Fora do escopo; OpenAPI ativo só em Development | Todas |

Se o usuário mudar qualquer item, atualize esta tabela e o `ETAPAS.md` antes de implementar.

## Regras gerais

1. **Uma etapa por resposta.** Nunca implemente a etapa seguinte sem o usuário confirmar. Ao final, pergunte se pode seguir.
2. **Antes de codar, leia o progresso.** Procure `ETAPAS.md` na raiz da solução (`EstudoServicos/`). Se não existir, crie-o com a lista de etapas do roteiro, todas pendentes.
3. **Explique antes do código.** Em 3 a 6 linhas, diga o que a etapa faz e por que existe no contexto de concorrência, paralelismo ou microsserviços.
4. **C# idiomático, nomes em português** (`Produto`, `ReservarAsync`), comentários curtos em português quando agregarem.
5. **Não introduza arquitetura extra.** Sem camada de serviço, MediatR, AutoMapper ou similares. DTOs só quando a etapa pedir ou quando expor a entidade causar problema real (ciclos de navegação no JSON, por exemplo); nesse caso justifique em uma linha.
6. **Nunca ler a base de outro serviço.** O Pedidos não acessa o schema `catalogo`; o Catálogo não acessa `pedidos`.
7. **Verifique antes de encerrar.** Rode `dotnet build` e, quando aplicável, migrations, `dotnet run` e uma chamada HTTP de teste. Se falhar, corrija antes de responder.
8. **Atualize o `ETAPAS.md`** com a etapa concluída, a data e uma linha do que foi feito.

## Padrões de qualidade

- Métodos de I/O sempre `async`, retornando `Task` ou `Task<T>`. Nunca `.Result`, `.Wait()` ou `async void`.
- Propague `CancellationToken` do controller até o repositório.
- Consultas somente leitura usam `AsNoTracking()`.
- Estado compartilhado em memória precisa ser thread-safe: `lock`, `SemaphoreSlim`, `Interlocked` ou coleções `Concurrent*`.
- Paralelismo só para trabalho de CPU. Para I/O, `async/await` e `Task.WhenAll`.
- `DbContext` é `Scoped` e **não é thread-safe**: nunca use o mesmo `DbContext` em tarefas paralelas. Para trabalho paralelo com banco, crie um escopo (`IServiceScopeFactory`) ou use `IDbContextFactory` por tarefa.
- Datas sempre em UTC (`DateTime.UtcNow`).
- Alterações de estoque e a `MovimentacaoEstoque` correspondente ficam na mesma transação.
- Connection string e senhas em `appsettings.json` (ambiente de estudo).
- Pacotes `Microsoft.EntityFrameworkCore.*` e `Npgsql.EntityFrameworkCore.PostgreSQL` na mesma versão maior do SDK em uso.

## Estrutura alvo da solução

```
EstudoServicos/
├── ETAPAS.md
├── docker-compose.yml
├── EstudoServicos.slnx
├── Catalogo.Api/
│   ├── Controllers/    (ProdutosController, EstoqueController)
│   ├── Data/           (AppDbContext, schema "catalogo", Seed)
│   ├── Interfaces/
│   ├── Models/         (Produto, Estoque, MovimentacaoEstoque, TipoMovimentacao)
│   ├── Repositories/
│   └── Program.cs
└── Pedidos.Api/
    ├── Controllers/    (ClientesController, PedidosController)
    ├── Data/           (AppDbContext, schema "pedidos", Seed)
    ├── Interfaces/
    ├── Models/         (Cliente, Pedido, ItemPedido, Pagamento e enums)
    ├── Repositories/
    ├── Workers/        (BackgroundService, criado na etapa 8)
    └── Program.cs
```

A pasta `Workers` é a única adição fora das pastas acordadas; explique isso ao usuário quando for criá-la.

## Roteiro de etapas

Siga a ordem. Cada item é uma etapa.

### Etapa 0: Infraestrutura e solução
- Conferir `dotnet --list-sdks`; registrar a versão do .NET em `ETAPAS.md`.
- Não criar `docker-compose.yml`: o PostgreSQL 17 já roda (servidor `dev`, porta 5432).
- Criar o database `estudo` nesse servidor (ex.: `CREATE DATABASE estudo;`) e os schemas `catalogo` e `pedidos`, se preferir criá-los manualmente.
- Criar `EstudoServicos.slnx` e `ETAPAS.md`.
- Verificar: conectar em `localhost:5432`, database `estudo`, e confirmar a conexão com `psql` ou Npgsql.
- Conceito: banco compartilhado com schemas separados como meio-termo didático.

### Etapa 1: Catálogo, modelo e persistência
- Criar `Catalogo.Api` (`dotnet new webapi`), adicionar ao sln e instalar os pacotes do EF Core e Npgsql.
- Criar `Produto`, `Estoque`, `MovimentacaoEstoque` e `TipoMovimentacao` conforme `references/modelo-de-dados.md`.
- `AppDbContext` com schema `catalogo` e o mapeamento da referência (inclui `Versao` como xmin e a constraint `Quantidade >= 0`).
- Migration `InicialCatalogo` e `dotnet ef database update`.
- Seed de 20 produtos com estoque, chamado no `Program.cs` em Development.
- Verificar: tabelas `produtos`, `estoques` e `movimentacoes_estoque` existem no schema `catalogo` e o seed populou os dados.
- Conceito: schema por serviço, relação 1:1 e constraint como última defesa.

### Etapa 2: Catálogo, repositório e endpoints básicos
- `IProdutoRepository`/`ProdutoRepository` (listar com estoque, obter por id, adicionar) e `IEstoqueRepository`/`EstoqueRepository` (obter por produto, repor estoque com movimentação de `Entrada`).
- `ProdutosController`: GET lista, GET por id (404 se não existir), POST.
- `EstoqueController`: GET `/api/estoque/{produtoId}` e POST `/api/estoque/{produtoId}/repor`.
- Registrar tudo com `AddScoped` no `Program.cs`.
- Verificar com `curl` ou arquivo `.http`.
- Conceito: async de ponta a ponta e transação para estoque mais movimentação.

### Etapa 3: Catálogo, paralelismo para CPU (relatório)
- `GET /api/relatorios/valor-estoque-por-categoria`: valor em estoque (`Preco * Quantidade`) agregado por categoria.
- Endpoint de benchmark que gera uma lista artificial grande em memória (ex.: 2 milhões de itens, parâmetro `quantidade`) e calcula a mesma agregação de forma sequencial, com PLINQ e com `Parallel.ForEach`, retornando o tempo de cada uma com `Stopwatch`.
- Agregação paralela thread-safe: acumuladores locais (`localInit`/`localFinally`) ou `ConcurrentDictionary`, nunca um contador compartilhado sem proteção.
- Verificar: os resultados são idênticos e o paralelo é mais rápido em máquina com vários núcleos.
- Conceito: paralelismo é para CPU; `async` não ajudaria aqui.

### Etapa 4: Pedidos, modelo e persistência
- Criar `Pedidos.Api` com a mesma estrutura de pastas.
- Criar `Cliente`, `Pedido`, `ItemPedido`, `Pagamento` e os enums conforme `references/modelo-de-dados.md`.
- `AppDbContext` com schema `pedidos` e o mapeamento da referência.
- Migration `InicialPedidos`, seed de 5 clientes e `ClientesController` com GET lista e GET por id.
- Verificar: tabelas `clientes`, `pedidos`, `itens_pedido` e `pagamentos` existem no schema `pedidos`.
- Conceito: cada serviço é dono dos seus dados; `ProdutoId` é só um número, sem FK.

### Etapa 5: Pedidos conversa com o Catálogo
- `ICatalogoClient` (em `Interfaces`) e `CatalogoClient` (HttpClient tipado), com URL base no `appsettings.json` e timeout configurado.
- Métodos: obter produto com estoque por id.
- Verificar: o Pedidos busca um produto do Catálogo que está rodando em outra porta.
- Conceito: comunicação síncrona entre serviços, timeout e falha parcial.

### Etapa 6: Reserva de estoque no Catálogo (concorrência no banco)
- Endpoints no Catálogo: `POST /api/estoque/reservar` (lista de produto e quantidade, com `PedidoId`) e `POST /api/estoque/estornar` (idempotente, ver invariantes).
- Todos os itens da reserva ou nenhum: transação única. Estoque insuficiente retorna 409 com os produtos faltantes.
- Primeira implementação: bloqueio pessimista com `SELECT ... FOR UPDATE` (SQL cru via `FromSqlRaw` ou `ExecuteSqlRaw`) dentro de transação, ordenando os produtos por id para evitar deadlock.
- Segunda implementação (mesmo endpoint, escolhida por parâmetro de configuração): concorrência otimista com `Versao` (xmin), tratando `DbUpdateConcurrencyException` com nova tentativa limitada.
- Teste de disputa: disparar 50 reservas simultâneas do produto com estoque 1 (script com `curl` em paralelo ou um pequeno console) e conferir que exatamente 1 vence e o estoque não fica negativo.
- Conceito: pessimista versus otimista, deadlock e ordem de aquisição de locks.

### Etapa 7: Criar pedido (fluxo completo com compensação)
- `POST /api/pedidos` recebe `ClienteId`, método de pagamento e itens (produto e quantidade).
- Busca os produtos no Catálogo **em paralelo** com `Task.WhenAll`; produto inexistente ou inativo retorna 400 com os ids problemáticos.
- Reserva o estoque no Catálogo, cria `Pedido` e `ItemPedido` (copiando nome e preço do Catálogo) e `Pagamento` pendente.
- Simula o pagamento (atraso artificial e aprovação aleatória). Aprovado: pedido `Pago`. Recusado: pedido `Cancelado` e chamada de estorno ao Catálogo.
- Se a criação falhar depois da reserva, estornar também (compensação).
- Endpoint `GET /api/pedidos/{id}` retornando pedido, itens e pagamento.
- Medir `Task.WhenAll` contra um `foreach` com `await` sequencial com `Stopwatch` e log.
- Conceito: transação distribuída sem 2PC, compensação (saga simples) e I/O concorrente.

### Etapa 8: Pagamento em segundo plano com Channel
- Criar `PagamentoWorker` (`BackgroundService`) na pasta `Workers`, consumindo `Channel<int>` (id do pedido) criado com `Channel.CreateBounded` e capacidade definida.
- `POST /api/pedidos` passa a responder 202 Accepted com o pedido `Pendente`; o worker processa o pagamento e atualiza o status. O worker usa `IServiceScopeFactory` para obter um `DbContext` por mensagem.
- Opcional: consumir com vários leitores em paralelo, com limite de concorrência.
- Verificar: enviar vários pedidos seguidos e ver os status mudarem sem bloquear a requisição.
- Conceito: produtor/consumidor, backpressure e desacoplamento temporal.

### Etapa 9: Estudo de condição de corrida
- Endpoint isolado de estudo, ex.: `POST /api/estudo/contador/incrementar`, incrementando um contador estático.
- Primeiro sem proteção, demonstrando a perda de incrementos com 1000 requisições paralelas; depois com `Interlocked.Increment` e com `lock`, comparando resultado e tempo.
- Ao final, remover ou isolar o código para não poluir a API.
- Conceito: race condition, atomicidade e alternativas ao `lock`.

### Etapa 10 (opcional): Mensageria
- Só iniciar se o usuário pedir. Trocar o `Channel<T>` por RabbitMQ ou Azure Service Bus, mantendo o `BackgroundService` como consumidor. Confirmar o broker e a extensão do docker-compose antes.

## Como responder em cada invocação

1. Leia `ETAPAS.md`, identifique a próxima etapa pendente e leia `references/modelo-de-dados.md` se a etapa envolver entidades. Se o usuário pediu uma etapa específica, confirme se as anteriores estão concluídas; se não, avise e sugira fechar a lacuna.
2. Apresente a etapa: objetivo, o que será criado e o conceito, em 3 a 6 linhas.
3. Implemente somente os arquivos da etapa. Mostre arquivos novos ou alterados com caminho completo.
4. Rode a verificação. Se não for possível executar comandos, diga quais comandos o usuário deve rodar e o resultado esperado.
5. Atualize `ETAPAS.md`.
6. Finalize com: o que funcionou e como testar, uma ou duas perguntas de compreensão opcionais sobre o conceito e a pergunta "Posso seguir para a etapa N+1?".

## Quando algo der errado

- **Docker ou PostgreSQL indisponível:** pare e peça ao usuário para subir o banco; não contorne com SQLite sem combinar. Em Linux, se o Docker exigir `sudo`, oriente a adicionar o usuário ao grupo `docker`.
- **Erro de migration:** verifique a connection string e o schema antes de apagar migrations; só apague `Migrations` com acordo do usuário.
- **Porta em uso:** sugira trocar a porta em `launchSettings.json` e refletir a mudança na URL base do `CatalogoClient`.
- **Datas com erro de `Kind`:** o Npgsql exige UTC em `timestamp with time zone`; corrija usando `DateTime.UtcNow`.
- **Usuário quer simplificar ou mudar o roteiro:** aceite, atualize `ETAPAS.md` e registre a decisão.

## Formato das respostas

- Português do Brasil, tom didático e direto.
- Blocos de código com a linguagem indicada (`csharp`, `bash`, `json`, `yaml`, `sql`).
- Quando só um método mudou, mostre apenas o trecho alterado com contexto suficiente.
- Prefira parágrafos curtos; use listas apenas para passo a passo de verificação.
