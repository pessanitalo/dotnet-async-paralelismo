using Catalogo.Api.Interfaces;
using Catalogo.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Api.Controllers;

[ApiController]
[Route("api/estoque")]
public class EstoqueController(IEstoqueRepository estoques) : ControllerBase
{
    [HttpGet("{produtoId:int}")]
    public async Task<ActionResult<Estoque>> Obter(int produtoId, CancellationToken ct)
    {
        var estoque = await estoques.ObterPorProdutoAsync(produtoId, ct);
        return estoque is null ? NotFound() : estoque;
    }

    [HttpPost("{produtoId:int}/repor")]
    public async Task<ActionResult<Estoque>> Repor(int produtoId, ReporEstoqueRequest req, CancellationToken ct)
    {
        if (req.Quantidade <= 0)
            return BadRequest("A quantidade deve ser maior que zero.");

        try
        {
            var estoque = await estoques.ReporAsync(produtoId, req.Quantidade, ct);
            return estoque is null ? NotFound() : estoque;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("O estoque foi alterado por outra operação. Tente novamente.");
        }
    }

    [HttpPost("reservar")]
    public async Task<IActionResult> Reservar(ReservarRequest req, CancellationToken ct)
    {
        if (req.PedidoId <= 0)
            return BadRequest("PedidoId é obrigatório.");
        if (req.Itens is not { Count: > 0 } || req.Itens.Any(i => i.Quantidade <= 0))
            return BadRequest("Informe ao menos um item e use quantidades maiores que zero.");

        var resultado = await estoques.ReservarAsync(req.PedidoId, req.Itens, ct);

        if (resultado.Sucesso) return Ok(new { req.PedidoId, reservado = true });

        return Conflict(new
        {
            req.PedidoId,
            reservado = false,
            erro = resultado.Erro ?? "Estoque insuficiente.",
            faltantes = resultado.Faltantes
        });
    }

    [HttpPost("estornar")]
    public async Task<IActionResult> Estornar(EstornarRequest req, CancellationToken ct)
    {
        if (req.PedidoId <= 0)
            return BadRequest("PedidoId é obrigatório.");

        var estornados = await estoques.EstornarAsync(req.PedidoId, ct);
        if (estornados is null) return NotFound($"O pedido {req.PedidoId} não possui reservas.");

        return Ok(new { req.PedidoId, estornados });
    }
}
