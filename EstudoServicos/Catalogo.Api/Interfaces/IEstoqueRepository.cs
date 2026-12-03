using Catalogo.Api.Models;

namespace Catalogo.Api.Interfaces;

public interface IEstoqueRepository
{
    Task<Estoque?> ObterPorProdutoAsync(int produtoId, CancellationToken ct);

    /// <summary>Soma a quantidade ao estoque e grava a movimentação de Entrada. Retorna null se o produto não tem estoque.</summary>
    Task<Estoque?> ReporAsync(int produtoId, int quantidade, CancellationToken ct);

    /// <summary>Reserva todos os itens ou nenhum, na mesma transação.</summary>
    Task<ResultadoReserva> ReservarAsync(int pedidoId, IReadOnlyList<ItemReserva> itens, CancellationToken ct);

    /// <summary>Devolve ao estoque o que o pedido reservou. Idempotente. Retorna null se o pedido não tem reservas.</summary>
    Task<List<ItemEstornado>?> EstornarAsync(int pedidoId, CancellationToken ct);
}
