using Pedidos.Api.Models;

namespace Pedidos.Api.Interfaces;

public interface IClienteRepository
{
    Task<List<Cliente>> ListarAsync(CancellationToken ct);
    Task<Cliente?> ObterPorIdAsync(int id, CancellationToken ct);
}
