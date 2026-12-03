using Pedidos.Api.Models;

namespace Pedidos.Api.Interfaces;

public interface IPedidoRepository
{
    Task<Pedido> AdicionarAsync(Pedido pedido, CancellationToken ct);
    Task<Pedido?> ObterAsync(int id, CancellationToken ct);
    Task<List<int>> ListarPendentesAsync(CancellationToken ct);

    /// <summary>
    /// Fecha o pagamento: aprovado leva o pedido a Pago; recusado, a Cancelado.
    /// Só age em pedido Pendente e retorna false se ele já estava finalizado (idempotente).
    /// </summary>
    Task<bool> FinalizarAsync(int pedidoId, bool aprovado, string? motivo, CancellationToken ct);
}
