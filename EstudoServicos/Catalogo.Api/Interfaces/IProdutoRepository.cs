using Catalogo.Api.Models;

namespace Catalogo.Api.Interfaces;

public interface IProdutoRepository
{
    Task<List<Produto>> ListarAsync(CancellationToken ct);
    Task<Produto?> ObterPorIdAsync(int id, CancellationToken ct);
    Task<Produto> AdicionarAsync(Produto produto, CancellationToken ct);
}
