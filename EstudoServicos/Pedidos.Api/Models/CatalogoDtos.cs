namespace Pedidos.Api.Models;

// Contrato do Catálogo visto pelo Pedidos. Não compartilhamos classes entre serviços:
// cada um só conhece o JSON que o outro expõe.
public record ProdutoCatalogo(
    int Id,
    string Nome,
    string Categoria,
    decimal Preco,
    bool Ativo,
    EstoqueCatalogo? Estoque);

public record EstoqueCatalogo(int ProdutoId, int Quantidade);

public record ItemReservaCatalogo(int ProdutoId, int Quantidade);
public record ReservarCatalogoRequest(int PedidoId, List<ItemReservaCatalogo> Itens);
public record EstornarCatalogoRequest(int PedidoId);
public record FaltaCatalogo(int ProdutoId, int Solicitado, int Disponivel);
public record RespostaReservaCatalogo(bool Reservado, string? Erro, List<FaltaCatalogo>? Faltantes);

/// <summary>Resultado da reserva já traduzido para o Pedidos (sem expor HTTP).</summary>
public record ResultadoReservaCatalogo(bool Sucesso, string? Erro, List<FaltaCatalogo> Faltantes);
