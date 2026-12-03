# Modelo de dados do EstudoServicos

Use este arquivo como fonte única das classes de domínio. Copie as classes na etapa indicada no roteiro, sem renomear propriedades. Se o usuário pedir uma mudança, atualize este arquivo primeiro e depois o código.

## Sumário

1. Visão geral e relacionamentos
2. Catálogo (schema `catalogo`)
3. Pedidos (schema `pedidos`)
4. Mapeamento no EF Core
5. Dados de teste (seed)
6. Regras e invariantes

## 1. Visão geral e relacionamentos

```
CATALOGO (schema catalogo)                 PEDIDOS (schema pedidos)

Produto 1 ─── 1 Estoque                    Cliente 1 ─── N Pedido
   │                                       Pedido  1 ─── N ItemPedido
   └── 1 ─── N MovimentacaoEstoque         Pedido  1 ─── 1 Pagamento

Ligações entre serviços (apenas números, sem chave estrangeira):
  ItemPedido.ProdutoId  ->  Produto.Id
  MovimentacaoEstoque.PedidoId  ->  Pedido.Id
```

Dentro de um serviço há chaves estrangeiras normais. Entre serviços, nunca: o Pedidos só conhece `ProdutoId` e pergunta ao Catálogo pela API.

## 2. Catálogo (schema `catalogo`)

### Enum

```csharp
namespace Catalogo.Api.Models;

public enum TipoMovimentacao
{
    Entrada = 1,   // reposição de estoque
    Reserva = 2,   // baixa por pedido
    Estorno = 3    // devolução por pedido cancelado
}
```

### Produto

```csharp
namespace Catalogo.Api.Models;

public class Produto
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Descricao { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public decimal Preco { get; set; }
    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Estoque? Estoque { get; set; }
}
```

`Categoria` existe para o relatório de paralelismo (valor em estoque por categoria).

### Estoque

```csharp
namespace Catalogo.Api.Models;

public class Estoque
{
    public int ProdutoId { get; set; }          // PK e FK (relação 1:1 com Produto)
    public int Quantidade { get; set; }
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;

    // Token de concorrência otimista (xmin do PostgreSQL), usado na etapa de reserva
    public uint Versao { get; set; }

    public Produto? Produto { get; set; }
}
```

### MovimentacaoEstoque

```csharp
namespace Catalogo.Api.Models;

public class MovimentacaoEstoque
{
    public long Id { get; set; }
    public int ProdutoId { get; set; }
    public TipoMovimentacao Tipo { get; set; }
    public int Quantidade { get; set; }          // sempre positiva; o Tipo indica o sentido
    public int? PedidoId { get; set; }           // referência lógica ao Pedidos, sem FK
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Produto? Produto { get; set; }
}
```

## 3. Pedidos (schema `pedidos`)

### Enums

```csharp
namespace Pedidos.Api.Models;

public enum StatusPedido
{
    Pendente = 1,
    Pago = 2,
    Cancelado = 3
}

public enum StatusPagamento
{
    Pendente = 1,
    Aprovado = 2,
    Recusado = 3
}

public enum MetodoPagamento
{
    Pix = 1,
    Cartao = 2,
    Boleto = 3
}
```

### Cliente

```csharp
namespace Pedidos.Api.Models;

public class Cliente
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<Pedido> Pedidos { get; set; } = [];
}
```

Sem senha e sem login: o cliente só dá um dono ao pedido.

### Pedido

```csharp
namespace Pedidos.Api.Models;

public class Pedido
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public StatusPedido Status { get; set; } = StatusPedido.Pendente;
    public decimal Total { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Cliente? Cliente { get; set; }
    public List<ItemPedido> Itens { get; set; } = [];
    public Pagamento? Pagamento { get; set; }
}
```

### ItemPedido

```csharp
namespace Pedidos.Api.Models;

public class ItemPedido
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public int ProdutoId { get; set; }            // referência lógica ao Catálogo, sem FK
    public string NomeProduto { get; set; } = string.Empty;   // foto do nome no momento da compra
    public int Quantidade { get; set; }
    public decimal PrecoUnitario { get; set; }    // foto do preço no momento da compra

    public Pedido? Pedido { get; set; }
}
```

`NomeProduto` e `PrecoUnitario` são copiados do Catálogo na criação do pedido. Assim o histórico não muda se o produto for editado depois.

### Pagamento

```csharp
namespace Pedidos.Api.Models;

public class Pagamento
{
    public int Id { get; set; }
    public int PedidoId { get; set; }             // relação 1:1 com Pedido
    public decimal Valor { get; set; }
    public MetodoPagamento Metodo { get; set; }
    public StatusPagamento Status { get; set; } = StatusPagamento.Pendente;
    public string? MotivoRecusa { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessadoEm { get; set; }

    public Pedido? Pedido { get; set; }
}
```

## 4. Mapeamento no EF Core

Regras gerais: nomes de tabela e coluna em snake_case minúsculo, enums gravados como texto (`HasConversion<string>()`), valores monetários com `HasPrecision(12, 2)`, datas em UTC.

### Catálogo: trechos do `OnModelCreating`

```csharp
modelBuilder.HasDefaultSchema("catalogo");

modelBuilder.Entity<Produto>(e =>
{
    e.ToTable("produtos");
    e.Property(p => p.Nome).HasMaxLength(200).IsRequired();
    e.Property(p => p.Descricao).HasMaxLength(1000);
    e.Property(p => p.Categoria).HasMaxLength(100).IsRequired();
    e.Property(p => p.Preco).HasPrecision(12, 2);
    e.HasIndex(p => p.Categoria);
    e.HasOne(p => p.Estoque)
     .WithOne(s => s.Produto)
     .HasForeignKey<Estoque>(s => s.ProdutoId);
});

modelBuilder.Entity<Estoque>(e =>
{
    e.ToTable("estoques");
    e.HasKey(s => s.ProdutoId);
    // Mapeia a coluna de sistema xmin do PostgreSQL como token de concorrência
    e.Property(s => s.Versao).IsRowVersion();
    e.ToTable(t => t.HasCheckConstraint("ck_estoques_quantidade", "\"Quantidade\" >= 0"));
});

modelBuilder.Entity<MovimentacaoEstoque>(e =>
{
    e.ToTable("movimentacoes_estoque");
    e.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);
    e.HasIndex(m => m.ProdutoId);
    e.HasIndex(m => m.PedidoId);
    e.HasOne(m => m.Produto).WithMany().HasForeignKey(m => m.ProdutoId);
});
```

A constraint `Quantidade >= 0` é a última linha de defesa contra estoque negativo, mesmo que o código tenha uma falha de concorrência. Se o nome da coluna ficar diferente por causa de uma convenção de nomes, ajuste o texto da constraint.

### Pedidos: trechos do `OnModelCreating`

```csharp
modelBuilder.HasDefaultSchema("pedidos");

modelBuilder.Entity<Cliente>(e =>
{
    e.ToTable("clientes");
    e.Property(c => c.Nome).HasMaxLength(200).IsRequired();
    e.Property(c => c.Email).HasMaxLength(200).IsRequired();
    e.HasIndex(c => c.Email).IsUnique();
});

modelBuilder.Entity<Pedido>(e =>
{
    e.ToTable("pedidos");
    e.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
    e.Property(p => p.Total).HasPrecision(12, 2);
    e.HasIndex(p => p.Status);
    e.HasOne(p => p.Cliente).WithMany(c => c.Pedidos).HasForeignKey(p => p.ClienteId);
    e.HasMany(p => p.Itens).WithOne(i => i.Pedido).HasForeignKey(i => i.PedidoId);
    e.HasOne(p => p.Pagamento).WithOne(g => g.Pedido).HasForeignKey<Pagamento>(g => g.PedidoId);
});

modelBuilder.Entity<ItemPedido>(e =>
{
    e.ToTable("itens_pedido");
    e.Property(i => i.NomeProduto).HasMaxLength(200).IsRequired();
    e.Property(i => i.PrecoUnitario).HasPrecision(12, 2);
});

modelBuilder.Entity<Pagamento>(e =>
{
    e.ToTable("pagamentos");
    e.Property(g => g.Valor).HasPrecision(12, 2);
    e.Property(g => g.Metodo).HasConversion<string>().HasMaxLength(20);
    e.Property(g => g.Status).HasConversion<string>().HasMaxLength(20);
    e.Property(g => g.MotivoRecusa).HasMaxLength(300);
});
```

Observação sobre datas: o Npgsql exige `DateTime` com `Kind = Utc` para colunas `timestamp with time zone`. Use sempre `DateTime.UtcNow`.

## 5. Dados de teste (seed)

Não usar `HasData` com `DateTime.UtcNow` (gera migrations instáveis). Fazer o seed em um método chamado no `Program.cs` quando o ambiente for Development, e só se a tabela estiver vazia.

| Serviço | Quantidade | Conteúdo |
|---|---|---|
| Catálogo | 20 produtos em 4 categorias | Preços entre 10,00 e 500,00; cada produto com um `Estoque` entre 0 e 100, incluindo 2 produtos com estoque 1 (para testar disputa pela última unidade) e 1 com estoque 0 |
| Pedidos | 5 clientes | Nomes e e-mails fictícios (`@exemplo.com`) |

Usar valores determinísticos (por exemplo, gerados com uma `Random` de semente fixa) para que os testes sejam repetíveis.

## 6. Regras e invariantes

- `Estoque.Quantidade` nunca fica abaixo de zero.
- Toda alteração de estoque gera uma `MovimentacaoEstoque` na mesma transação.
- `Pedido.Total` é a soma de `Quantidade * PrecoUnitario` dos itens.
- Um pedido só vai para `Pago` se o `Pagamento` estiver `Aprovado`.
- Pagamento `Recusado` leva o pedido a `Cancelado` e dispara o estorno do estoque (movimentação do tipo `Estorno`).
- O estorno deve ser idempotente: se já existir um `Estorno` para o mesmo `PedidoId` e `ProdutoId`, não repetir.
- Preço e nome do produto no item vêm do Catálogo no momento da criação do pedido, nunca do cliente da API.
