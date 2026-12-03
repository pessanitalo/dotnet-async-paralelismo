using Catalogo.Api.Interfaces;
using Catalogo.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace Catalogo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProdutosController(IProdutoRepository produtos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<Produto>>> Listar(CancellationToken ct) =>
        await produtos.ListarAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Produto>> ObterPorId(int id, CancellationToken ct)
    {
        var produto = await produtos.ObterPorIdAsync(id, ct);
        return produto is null ? NotFound() : produto;
    }

    [HttpPost]
    public async Task<ActionResult<Produto>> Criar(CriarProdutoRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Nome) || string.IsNullOrWhiteSpace(req.Categoria))
            return BadRequest("Nome e Categoria são obrigatórios.");
        if (req.Preco < 0 || req.QuantidadeInicial < 0)
            return BadRequest("Preço e quantidade inicial não podem ser negativos.");

        var produto = new Produto
        {
            Nome = req.Nome,
            Descricao = req.Descricao,
            Categoria = req.Categoria,
            Preco = req.Preco,
            Estoque = new Estoque { Quantidade = req.QuantidadeInicial }
        };

        await produtos.AdicionarAsync(produto, ct);
        return CreatedAtAction(nameof(ObterPorId), new { id = produto.Id }, produto);
    }
}
