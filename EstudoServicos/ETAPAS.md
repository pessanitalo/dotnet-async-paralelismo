# Progresso: EstudoServicos

- .NET SDK: 10.0.115 (a solução usa o formato `.slnx`, padrão do .NET 10)
- PostgreSQL 17.12, container `csvstream-postgres-dev`, `localhost:5432`, database `estudo`, schemas `catalogo` e `pedidos`

## Decisões
- Banco já em execução (fora da solução); sem `docker-compose.yml`.
- Connection string em `appsettings.Development.json` (no `.gitignore`).

## Etapas

- [x] **0. Infraestrutura e solução** (2026-12-02): database `estudo` e schemas criados, `EstudoServicos.slnx` criado, conexão com senha validada.
- [x] **1. Catálogo: modelo e persistência** (2026-12-02): `Catalogo.Api` criada (Npgsql 10.0.4, EF Design 10.0.15), models, `AppDbContext`, migration `InicialCatalogo` aplicada e seed de 20 produtos.
- [x] **2. Catálogo: repositório e endpoints básicos** (2026-12-02): repositórios de Produto e Estoque, `ProdutosController` e `EstoqueController` testados com curl (porta 5101).
- [x] **3. Catálogo: paralelismo para CPU (relatório)** (2026-12-02): `RelatoriosController` com `valor-estoque-por-categoria` e `benchmark`. Com 2M itens em 12 núcleos: sequencial 439 ms, PLINQ 422 ms, Parallel.ForEach 140 ms, resultados idênticos.
- [x] **4. Pedidos: modelo e persistência** (2026-12-02): `Pedidos.Api` (porta 5102), models, `AppDbContext`, migration `InicialPedidos`, seed de 5 clientes e `ClientesController`.
- [x] **5. Pedidos conversa com o Catálogo** (2026-12-02): `ICatalogoClient`/`CatalogoClient` (HttpClient tipado, `Catalogo:BaseUrl` e timeout de 5 s no `appsettings.json`). Endpoint de diagnóstico `GET /api/catalogo/produtos/{id}` no Pedidos: 200, 404 e 502 com o Catálogo parado.
- [x] **6. Reserva de estoque no Catálogo (concorrência no banco)** (2026-12-02): `POST /api/estoque/reservar` e `/estornar`. Estratégia por config `Estoque:EstrategiaReserva` (`Pessimista` padrão ou `Otimista`). Teste de disputa com 50 reservas simultâneas do produto 1 (estoque 1): 1 vence e 49 recebem 409, nas duas estratégias.
- [x] **7. Criar pedido (fluxo completo com compensação)** (2026-12-02): `POST /api/pedidos` e `GET /api/pedidos/{id}`. Busca de produtos com `Task.WhenAll`, reserva no Catálogo, compensação (estorno) em falha ou recusa. Comparação foreach/await x WhenAll em `GET /api/estudo/busca-paralela` (20 produtos: 127 ms x 41 ms).
- [x] **8. Pagamento em segundo plano com Channel** (2026-12-02): `PagamentoWorker` (3 leitores, `Channel<int>` limitado a 100). `POST /api/pedidos` agora responde 202 com o pedido Pendente. Pedidos pendentes voltam para a fila ao reiniciar o serviço.
- [x] **9. Estudo de condição de corrida** (2026-12-02): `EstudoController` (só em Development, isolado em um arquivo). Com 1M de incrementos em 12 núcleos: sem proteção perdeu 669.700, `Interlocked` e `lock` não perderam nenhum (85 ms x 206 ms).
- [ ] 10. (opcional) Mensageria
