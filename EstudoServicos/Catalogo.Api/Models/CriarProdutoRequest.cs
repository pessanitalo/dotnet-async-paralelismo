namespace Catalogo.Api.Models;

// Evita que o cliente da API defina Id, CriadoEm ou Estoque diretamente.
public record CriarProdutoRequest(
    string Nome,
    string? Descricao,
    string Categoria,
    decimal Preco,
    int QuantidadeInicial = 0);

public record ReporEstoqueRequest(int Quantidade);

public record ItemReserva(int ProdutoId, int Quantidade);
public record ReservarRequest(int PedidoId, List<ItemReserva> Itens);
public record EstornarRequest(int PedidoId);

public record Falta(int ProdutoId, int Solicitado, int Disponivel);

// Erro != null indica falha de regra que não é falta de estoque (ex.: pedido já reservado).
public record ResultadoReserva(bool Sucesso, List<Falta> Faltantes, string? Erro = null);

public record ItemEstornado(int ProdutoId, int Quantidade);
