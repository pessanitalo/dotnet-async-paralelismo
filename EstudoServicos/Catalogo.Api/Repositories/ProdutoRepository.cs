using Catalogo.Api.Data;
using Catalogo.Api.Interfaces;
using Catalogo.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Api.Repositories;

public class ProdutoRepository(AppDbContext db) : IProdutoRepository
{
    public Task<List<Produto>> ListarAsync(CancellationToken ct) =>
        db.Produtos.AsNoTracking()
            .Include(p => p.Estoque)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

    public Task<Produto?> ObterPorIdAsync(int id, CancellationToken ct) =>
        db.Produtos.AsNoTracking()
            .Include(p => p.Estoque)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Produto> AdicionarAsync(Produto produto, CancellationToken ct)
    {
        db.Produtos.Add(produto);
        await db.SaveChangesAsync(ct); // produto + estoque inicial na mesma transação
        return produto;
    }
}
