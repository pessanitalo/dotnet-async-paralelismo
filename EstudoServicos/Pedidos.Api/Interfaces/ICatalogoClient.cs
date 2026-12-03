using Pedidos.Api.Models;

namespace Pedidos.Api.Interfaces;

public interface ICatalogoClient
{
    /// <summary>Retorna o produto com estoque, ou null se o Catálogo responder 404.</summary>
    /// <exception cref="HttpRequestException">Catálogo indisponível ou com erro.</exception>
    /// <exception cref="TaskCanceledException">Timeout ou cancelamento.</exception>
    Task<ProdutoCatalogo?> ObterProdutoAsync(int produtoId, CancellationToken ct);

    /// <summary>Reserva todos os itens ou nenhum. Estoque insuficiente não lança: volta com Sucesso = false.</summary>
    Task<ResultadoReservaCatalogo> ReservarAsync(int pedidoId, IEnumerable<ItemReservaCatalogo> itens, CancellationToken ct);

    /// <summary>Devolve o estoque reservado pelo pedido. Idempotente; pedido sem reserva é tratado como sucesso.</summary>
    Task EstornarAsync(int pedidoId, CancellationToken ct);
}
