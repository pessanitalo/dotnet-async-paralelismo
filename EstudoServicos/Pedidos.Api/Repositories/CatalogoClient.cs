using System.Net;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Models;

namespace Pedidos.Api.Repositories;

// HttpClient tipado: a URL base e o timeout são configurados no Program.cs.
public class CatalogoClient(HttpClient http) : ICatalogoClient
{
    public async Task<ProdutoCatalogo?> ObterProdutoAsync(int produtoId, CancellationToken ct)
    {
        using var resposta = await http.GetAsync($"api/produtos/{produtoId}", ct);

        if (resposta.StatusCode == HttpStatusCode.NotFound) return null;

        resposta.EnsureSuccessStatusCode();
        return await resposta.Content.ReadFromJsonAsync<ProdutoCatalogo>(ct);
    }

    public async Task<ResultadoReservaCatalogo> ReservarAsync(
        int pedidoId, IEnumerable<ItemReservaCatalogo> itens, CancellationToken ct)
    {
        using var resposta = await http.PostAsJsonAsync(
            "api/estoque/reservar", new ReservarCatalogoRequest(pedidoId, itens.ToList()), ct);

        if (resposta.IsSuccessStatusCode)
            return new ResultadoReservaCatalogo(true, null, []);

        if (resposta.StatusCode == HttpStatusCode.Conflict)
        {
            var corpo = await resposta.Content.ReadFromJsonAsync<RespostaReservaCatalogo>(ct);
            return new ResultadoReservaCatalogo(false, corpo?.Erro ?? "Estoque insuficiente.", corpo?.Faltantes ?? []);
        }

        resposta.EnsureSuccessStatusCode(); // 400/500 etc. viram exceção
        throw new InvalidOperationException("Resposta inesperada do Catálogo.");
    }

    public async Task EstornarAsync(int pedidoId, CancellationToken ct)
    {
        using var resposta = await http.PostAsJsonAsync(
            "api/estoque/estornar", new EstornarCatalogoRequest(pedidoId), ct);

        // 404 = o pedido não tinha reserva: nada a estornar, e isso está certo.
        if (resposta.StatusCode == HttpStatusCode.NotFound) return;
        resposta.EnsureSuccessStatusCode();
    }
}
