using Catalogo.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Api.Data;

public static class Seed
{
    private static readonly string[] Categorias = ["Eletrônicos", "Livros", "Casa", "Esporte"];

    public static async Task ExecutarAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Produtos.AnyAsync(ct)) return;

        var rnd = new Random(42); // semente fixa: dados repetíveis
        var produtos = new List<Produto>();

        for (var i = 1; i <= 20; i++)
        {
            var categoria = Categorias[(i - 1) % Categorias.Length];
            var quantidade = i switch
            {
                1 or 2 => 1,   // disputa pela última unidade
                3 => 0,        // sem estoque
                _ => rnd.Next(5, 101)
            };

            produtos.Add(new Produto
            {
                Nome = $"{categoria} - Produto {i:00}",
                Descricao = $"Produto de teste {i:00}",
                Categoria = categoria,
                Preco = Math.Round(10m + (decimal)rnd.NextDouble() * 490m, 2),
                Estoque = new Estoque { Quantidade = quantidade }
            });
        }

        db.Produtos.AddRange(produtos);
        await db.SaveChangesAsync(ct);
    }
}
